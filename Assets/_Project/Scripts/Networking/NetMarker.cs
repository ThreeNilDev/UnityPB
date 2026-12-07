#if UNITYPB_FUSION
using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEngine;

/*
 * The networked marker: the same weapon as TestArena's, over a NetworkArray
 * and the real tick.
 *
 * Everything that decides what a shot does is in ProjectileSim and is shared
 * with Marker, which is the point of the arrangement -- TestArena proves the
 * mechanic with no runner in the scene, and this is the second adapter over
 * the same core rather than a second implementation of it. If the two ever
 * disagree about how a shot flies, the bug is in one of these files and not
 * in the core.
 *
 * What is networked is the trajectory and nothing else. Origin, velocity and
 * the fire tick are written once when the trigger goes and once more when the
 * slot is freed; where a shot *is* comes from a closed form over those and
 * the current tick, computed locally by everybody. So a shot in mid-air costs
 * no bandwidth at all. See Shot for why that mattered enough to design
 * around.
 *
 * Three roles, and the difference between them is the whole of the
 * netcode here:
 *
 *   state authority (the host)  simulates, and is the only one that may
 *                               apply damage.
 *   input authority (the shooter) simulates too, predicting its own fire so
 *                               the gun answers the trigger without waiting
 *                               for a round trip. Its hits are drawn but not
 *                               believed.
 *   everyone else (a proxy)     simulates nothing. It reads the trajectories
 *                               and draws them.
 */
// SimpleKCC because the aim comes from its networked look rotation, not from
// a camera pivot: see the Aim property for the bug that taught us that.
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(SimpleKCC))]
public class NetMarker : NetworkBehaviour
{
    /// Slots in the buffer. A const because [Capacity] is an attribute and
    /// needs a compile-time constant, so this one cannot be an inspector
    /// field the way Marker's is.
    ///
    /// 32 against a measured peak of 25 in the air at 8 shots a second with a
    /// 3 second lifetime. See the shooting section in CLAUDE.md for why 16
    /// was wrong.
    public const int ShotCapacity = 32;

    [SerializeField] private WeaponData data;

    [Tooltip("Height of the eyes above the feet. Matches NetPlayer's camera pivot, and is not pitched: pitching the eye height would move the whole head up and down.")]
    [SerializeField] private float eyeHeight = 1.6f;

    [Tooltip("Where the gun sits relative to the eyes, in aim space: right, down, forward. Pitches and yaws with the aim, so looking down swings the muzzle down and back the way a held gun does.")]
    [SerializeField] private Vector3 muzzleOffset = new Vector3(0.2f, -0.15f, 0.5f);

    [Tooltip("Optional. Left empty on the prefab, because a prefab cannot hold a reference to a scene object and these bodies are spawned at runtime -- so the pool is found in the scene instead. Set it to override that.")]
    [SerializeField] private PaintballPool pool;

    private SimpleKCC kcc;

    /// Where the shot is aimed, taken from the KCC's look rotation rather
    /// than from a camera pivot's transform.
    ///
    /// This distinction was a real bug and an instructive one. The muzzle
    /// used to be a child of NetPlayer's camera pivot, and that pivot is
    /// pitched in LateUpdate behind a `!HasInputAuthority` early-out --
    /// correctly, because it carries the camera and a camera only matters to
    /// its owner. So on the host, every *remote* player's pivot sat at zero
    /// pitch, and the host fired their shots level however they were aiming.
    /// Since the host is what decides damage, aiming down at someone at close
    /// range meant the shot you predicted hit and the shot that counted went
    /// over their head. It read as "most bullets do not register".
    ///
    /// The KCC's look rotation is networked state, set from the tick's input,
    /// so the host has the right value for everyone. Deriving the aim from it
    /// means there is no view-only transform in the chain and nothing that
    /// depends on LateUpdate having run.
    private Quaternion Aim
    {
        get
        {
            Vector2 look = kcc.GetLookRotation(true, true);
            return Quaternion.Euler(look.x, look.y, 0f);
        }
    }

    /// Where shots leave from, built from the body's position and its aim.
    /// Identical on every machine for a given tick, which a transform read
    /// could not promise.
    private Vector3 Muzzle => transform.position + Vector3.up * eyeHeight + Aim * muzzleOffset;

    /// The trajectories. Written twice per shot and never in between.
    [Networked, Capacity(ShotCapacity)]
    private NetworkArray<Shot> Shots { get; }

    /// When the trigger may next fire, as an absolute simulation time.
    ///
    /// Absolute rather than a countdown, and so written only when a shot
    /// goes. A cooldown decremented per tick would be a float changing every
    /// tick, which is exactly the cost the trajectory design exists to avoid.
    [Networked] private float NextFireTime { get; set; }

    private ShotViews views;

    /// The pool is a scene service and this body is spawned from a prefab by
    /// NetworkRunner.Spawn, so there is no editor step at which the two could
    /// have been wired together -- which is how TestArena does it, per
    /// instance, and is not available here.
    ///
    /// Found once at Awake rather than per shot. If there is none the shots
    /// still fly and simply are not drawn, which is the right way round: the
    /// simulation must not depend on the pool, because the pool is local and
    /// the simulation is not.
    private void Awake()
    {
        kcc = GetComponent<SimpleKCC>();

        if (pool == null)
            pool = FindAnyObjectByType<PaintballPool>();

        if (pool == null)
            Debug.LogWarning($"{name}: no PaintballPool in the scene, so shots will fly without being drawn.", this);

        views = new ShotViews(pool, ShotCapacity);
    }

    public override void Despawned(NetworkRunner runner, bool hasState) => views?.HideAll();

    // ---------------------------------------------------------- simulation

    public override void FixedUpdateNetwork()
    {
        if (data == null || kcc == null)
            return;

        // A proxy has no say over these shots and no input to drive them. It
        // reads the trajectories and draws them in Render; stepping them here
        // as well would be a second, disagreeing simulation of state it does
        // not own.
        if (!HasStateAuthority && !HasInputAuthority)
            return;

        ShotRules rules = data.Rules;
        int tick = Runner.Tick;
        float deltaTime = Runner.DeltaTime;

        StepShots(tick, deltaTime, rules);
        StepTrigger(tick, deltaTime);
    }

    private void StepShots(int tick, float deltaTime, in ShotRules rules)
    {
        for (int i = 0; i < ShotCapacity; i++)
        {
            Shot shot = Shots[i];
            if (!shot.Occupied)
                continue;

            if (ProjectileSim.Expired(shot, tick, deltaTime, rules.Lifetime))
            {
                Shots.Set(i, default);
                continue;
            }

            if (!ProjectileSim.StepHits(shot, tick, deltaTime, rules, transform, out RaycastHit hit))
                continue;

            PaintballHit info = ProjectileSim.Describe(shot, hit, data, gameObject);

            // The damage is the host's to decide. A predicting client has
            // found the same hit and will draw it, but if it applied the
            // damage too the shot would be paid for twice -- once locally and
            // once when the host's answer arrives.
            if (HasStateAuthority && hit.collider.TryGetComponent(out IHittable hittable))
                hittable.TakeHit(info);

            // Cosmetics only on a tick being simulated for the first time.
            // Fusion re-runs past ticks when the host's answer arrives, and a
            // re-run would otherwise splatter the same wall again on every
            // correction.
            if (Runner.IsForward)
                EventBus<PaintballHit>.Raise(info);

            Shots.Set(i, default);
        }
    }

    private void StepTrigger(int tick, float deltaTime)
    {
        if (!GetInput(out NetInput input) || !input.Buttons.IsSet(NetButton.Fire))
            return;

        float nextFireTime = NextFireTime;
        bool firing = ProjectileSim.TryFire(ref nextFireTime, tick * deltaTime, data.ShotsPerSecond);
        NextFireTime = nextFireTime;

        if (!firing)
            return;

        int slot = FreeSlot();
        if (slot < 0)
            return;

        // The tick is the seed, so the spread is the same shot on the host and
        // on the shooter, and a re-run of this tick re-fires it rather than
        // rolling a fresh one. That is what WeaponSpread being a function
        // instead of a roll is for.
        Vector3 origin = Muzzle;
        Shots.Set(slot, ProjectileSim.Spawn(origin, Aim, data, tick));

        if (Runner.IsForward)
        {
            EventBus<ShotFired>.Raise(
                new ShotFired
                {
                    Origin = origin,
                    Shooter = gameObject,
                    ShooterTeam = Team.TeamOf(gameObject),
                }
            );
        }
    }

    private int FreeSlot()
    {
        for (int i = 0; i < ShotCapacity; i++)
        {
            if (!Shots[i].Occupied)
                return i;
        }
        return -1;
    }

    // ------------------------------------------------------------ the view

    /// Drawing is local on every machine, proxies included, and is the same
    /// three lines everywhere because a position is derived rather than
    /// stored: there is nothing to read off the simulation, so the view is
    /// computed from the trajectory at whatever moment it is wanted.
    ///
    /// Render rather than FixedUpdateNetwork, because a proxy never runs
    /// FixedUpdateNetwork at all and still has to see the shot.
    ///
    /// Expiry is judged locally rather than waited for. The host clears the
    /// slot when a shot runs out of lifetime, but that answer takes a round
    /// trip to arrive, and a ball is not worth drawing for a round trip after
    /// it should have gone.
    public override void Render()
    {
        if (data == null || views == null)
            return;

        ShotRules rules = data.Rules;
        int tick = Runner.Tick;
        float deltaTime = Runner.DeltaTime;

        for (int i = 0; i < ShotCapacity; i++)
        {
            Shot shot = Shots[i];

            if (shot.Occupied && !ProjectileSim.Expired(shot, tick, deltaTime, rules.Lifetime))
                views.Show(i, ProjectileSim.PositionAt(shot, tick, deltaTime, rules.Gravity));
            else
                views.Hide(i);
        }
    }
}
#endif
