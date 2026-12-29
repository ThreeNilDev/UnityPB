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

    [Tooltip("Where the gun sits relative to the eyes, in aim space: right, down, forward. Centred on purpose -- a sideways offset flies parallel to the view and so stays that far off the crosshair at every range, which on a 0.6 m torso ate two thirds of the margin for no gain, there being no gun model to line up with.")]
    [SerializeField] private Vector3 muzzleOffset = new Vector3(0f, -0.1f, 0.45f);

    [Tooltip("Optional. Left empty on the prefab, because a prefab cannot hold a reference to a scene object and these bodies are spawned at runtime -- so the pool is found in the scene instead. Set it to override that.")]
    [SerializeField] private PaintballPool pool;

    private SimpleKCC kcc;
    private NetHealth health;

    /// What the body is holding. Found rather than wired: these bodies are
    /// spawned at runtime, and this is the same reason the splat pool is
    /// found in Awake rather than referenced on the prefab.
    private WeaponSlots slots;

    /// Rate limit for the aim-drift warning. Not simulation state: a
    /// diagnostic that fires on a re-run would say the same thing twice.
    private int lastDriftWarningTick = -1000;

    /// Where the shot is aimed: the absolute aim the shooter reported with
    /// the tick, not an angle rebuilt from accumulated look deltas.
    ///
    /// This has been wrong twice, in two different ways, and both were worth
    /// the scar tissue.
    ///
    /// First the muzzle was a child of NetPlayer's camera pivot, which is
    /// pitched in LateUpdate behind a `!HasInputAuthority` early-out -- so on
    /// the host every remote player's pivot sat at zero pitch and their shots
    /// were fired level however they were aiming.
    ///
    /// Then the aim was taken from the KCC's look rotation, which is built by
    /// AddLookRotation summing the deltas in NetInput. That is accumulative,
    /// so the host's sum and the client's sum drift apart with any input
    /// lost, repeated or re-simulated, and the drift never heals. For the
    /// view that is the "little aim" NetInput's own comment accepts; for
    /// shooting it meant a client had to plaster the host in paint for one
    /// hit to count, while its own screen showed the paint landing.
    ///
    /// An absolute, carried with the tick, has no running total to diverge.
    /// Both machines build the same rotation from the same number, so the
    /// shot goes where the player was looking and the host agrees.
    private static Quaternion AimFrom(Vector2 look) => Quaternion.Euler(look.x, look.y, 0f);

    /// Where shots leave from, built from the body's position and the aim.
    /// Identical on both machines for a given tick, which neither a transform
    /// read nor a summed delta could promise.
    private Vector3 MuzzleAt(Quaternion aim)
        => transform.position + Vector3.up * eyeHeight + aim * muzzleOffset;

    /// The trajectories. Written twice per shot and never in between.
    [Networked, Capacity(ShotCapacity)]
    private NetworkArray<Shot> Shots { get; }

    /// When the trigger may next fire, as an absolute simulation time.
    ///
    /// Absolute rather than a countdown, and so written only when a shot
    /// goes. A cooldown decremented per tick would be a float changing every
    /// tick, which is exactly the cost the trajectory design exists to avoid.
    [Networked] private float NextFireTime { get; set; }

    // ---- how many, which is the only way to tell these faults apart ----
    //
    // "The shots register but not every shot" has at least four causes, and
    // from behind the gun they look identical:
    //
    //   the host never fired it      no input arrived for that tick, or the
    //                                buffer had no slot free
    //   the host fired and hit air   the shot expired in flight: aimed past,
    //                                or the arc fell short
    //   the host hit the wrong thing a wall, the ground, its own cover
    //   the host hit the body        and the damage is somewhere else
    //
    // Guessing between them has cost two rounds of fixes already, so each is
    // counted instead. Four ints that change only when the trigger goes or a
    // shot lands -- no per-tick cost, which is the same argument the whole
    // trajectory design rests on.
    //
    // They are host-authoritative, and the shooter keeps its own tally
    // beside them. **The gap between the two pairs is the diagnostic**, not
    // either number on its own: "you fired 20, the host fired 20, the host
    // landed 4" is a cast that disagrees, and "the host fired 6" is input
    // that never arrived. One burst answers it.

    /// Shots the state authority actually put into a slot.
    [Networked] private int FiredCount { get; set; }

    /// Of those, the ones whose cast struck anything at all.
    [Networked] private int StruckCount { get; set; }

    /// Of those, the ones that struck something that could be hurt.
    [Networked] private int LandedCount { get; set; }

    /// Shots the trigger allowed and the buffer had no room for. Counted
    /// because it is otherwise completely silent: the trigger still clicks,
    /// the rate still sounds right, and nothing comes out.
    [Networked] private int DroppedCount { get; set; }

    /// This machine's own view, not networked and so never corrected. On the
    /// host these match the networked pair exactly; on a predicting shooter
    /// they are what it thought happened, which is the half the host cannot
    /// tell you.
    private int localFired;
    private int localLanded;

    public int HostFired => FiredCount;
    public int HostStruck => StruckCount;
    public int HostLanded => LandedCount;
    public int HostDropped => DroppedCount;
    public int LocalFired => localFired;
    public int LocalLanded => localLanded;

    /// What the last shot actually struck, as a name and a layer.
    ///
    /// Worth its three lines many times over. "101 struck, 0 hit" says the
    /// shots are landing on something that cannot be hurt, and says nothing
    /// about *what* -- and the answer turned out to be the KCC's own collider,
    /// a capsule wrapped round the whole body on the Default layer, stopping
    /// every shot before it reached a hitbox. A splat appeared on the torso
    /// each time, so it looked exactly like a hit that was not being counted.
    ///
    /// Local rather than [Networked]: it is the host's own reading, the host
    /// is the one whose answer decides damage, and a string on the wire for a
    /// diagnostic is not a trade worth making.
    private string lastStruck = "-";

    public string LastStruck => lastStruck;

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
        health = GetComponent<NetHealth>();
        slots = GetComponent<WeaponSlots>();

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
            bool hittable = hit.collider.TryGetComponent(out IHittable target);

            // The damage is the host's to decide. A predicting client has
            // found the same hit and will draw it, but if it applied the
            // damage too the shot would be paid for twice -- once locally and
            // once when the host's answer arrives.
            if (HasStateAuthority)
            {
                StruckCount++;
                lastStruck = $"{hit.collider.name} L{hit.collider.gameObject.layer}{(hittable ? "" : "  NOT HITTABLE")}";

                if (hittable)
                {
                    LandedCount++;
                    target.TakeHit(info);
                }
            }

            // Cosmetics only on a tick being simulated for the first time.
            // Fusion re-runs past ticks when the host's answer arrives, and a
            // re-run would otherwise splatter the same wall again on every
            // correction. The local tally rides with them for the same
            // reason: a re-run would count one hit twice.
            if (Runner.IsForward)
            {
                if (hittable)
                    localLanded++;

                EventBus<PaintballHit>.Raise(info);
            }

            Shots.Set(i, default);
        }
    }

    private void StepTrigger(int tick, float deltaTime)
    {
        // Out means the trigger is dead. Only the trigger, though: StepShots
        // keeps running above, because a shot already in the air belongs to
        // the world rather than to the shooter, and deleting it mid-flight
        // would let a player save a team-mate by dying.
        if (health != null && health.IsOut)
            return;

        // A katana does not fire. The weapon says so, not this component:
        // WeaponData.kind, so a second melee weapon needs an asset and no
        // code. It stops the TRIGGER only -- shots already in the air are
        // stepped and resolved above, exactly as they are for a body that
        // has been eliminated, because a shot in flight belongs to the
        // world rather than to whoever is holding what now.
        //
        // A body with no WeaponSlots at all fires, which is every body built
        // before today and the bots.
        if (slots != null && !slots.CanFire)
            return;

        if (!GetInput(out NetInput input) || !input.Buttons.IsSet(NetButton.Fire))
            return;

        float nextFireTime = NextFireTime;
        bool firing = ProjectileSim.TryFire(ref nextFireTime, tick * deltaTime, data.ShotsPerSecond);
        NextFireTime = nextFireTime;

        if (!firing)
            return;

        int slot = FreeSlot();
        if (slot < 0)
        {
            if (HasStateAuthority)
                DroppedCount++;

            return;
        }

        Quaternion aim = AimFrom(input.Aim);
        WarnIfAimHasDrifted(input.Aim, tick);

        Vector3 origin = MuzzleAt(aim);

        // The tick is the seed, so the spread is the same shot on the host and
        // on the shooter, and a re-run of this tick re-fires it rather than
        // rolling a fresh one. That is what WeaponSpread being a function
        // instead of a roll is for.
        Shots.Set(slot, ProjectileSim.Spawn(origin, aim, data, tick));

        if (HasStateAuthority)
            FiredCount++;

        if (Runner.IsForward)
        {
            // The shooter's own count, prediction included -- so it can be
            // higher than the host's, which is exactly the disagreement this
            // is here to show.
            localFired++;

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

    /// Says out loud how far the host's summed-delta view of a shooter's aim
    /// has drifted from the aim that shooter reported.
    ///
    /// Here because the drift is the whole reason NetInput.Aim exists, and a
    /// fix for something invisible should leave behind a way to see it. If
    /// this stays quiet, the summed deltas were keeping up and the drift was
    /// not the cause of a miss; if it shouts, it was. Either way it is an
    /// answer rather than a guess.
    ///
    /// Host only, and only on a forward tick, and only for a body whose input
    /// comes from somewhere else -- the shooter comparing its own number with
    /// itself would always agree.
    private void WarnIfAimHasDrifted(Vector2 reported, int tick)
    {
        if (!HasStateAuthority || HasInputAuthority || !Runner.IsForward)
            return;

        // Once every couple of seconds at most: this is a diagnostic, not a
        // log of every shot in a burst.
        if (tick - lastDriftWarningTick < 100)
            return;

        Vector2 summed = kcc.GetLookRotation(true, true);
        float pitch = Mathf.Abs(Mathf.DeltaAngle(summed.x, reported.x));
        float yaw = Mathf.Abs(Mathf.DeltaAngle(summed.y, reported.y));

        if (pitch < 1.5f && yaw < 1.5f)
            return;

        lastDriftWarningTick = tick;
        Debug.LogWarning(
            $"{name}: the aim this client reported and the one the host summed from its look "
                + $"deltas differ by {pitch:F1} deg pitch, {yaw:F1} deg yaw. Shots use the "
                + "reported aim, so this is diagnostic rather than a fault -- but a large or "
                + "growing number is the drift that used to lose a client its hits.",
            this);
    }

    /// The first slot with nothing in it, or -1 when the marker already has
    /// its ceiling in the air.
    ///
    /// Dropping the shot is the right answer there rather than reusing the
    /// oldest slot: a ceiling reached means the fire rate and the lifetime
    /// together allow more shots than the buffer holds, which is a number to
    /// fix, not a thing to paper over by deleting a shot in flight.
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
    /// Has this body been checked for colliders its own weapon would stop on?
    private bool collidersChecked;

    /// Shout if anything on this body sits on a layer the weapon shoots and
    /// is not a hitbox.
    ///
    /// Because that failure is both fatal and reassuring to look at. A
    /// collider wrapped round the body stops every shot before it reaches a
    /// hitbox, the splat is parented to what was struck so paint appears on
    /// the torso, and no damage is ever applied -- it looks like hits that
    /// are not being counted, which sends you to the netcode. It cost three
    /// rounds of chasing exactly that.
    ///
    /// Checked here rather than in Spawned because SimpleKCC builds its
    /// collider at runtime from _settings.ColliderLayer, and whether it
    /// exists yet when Spawned runs is not something to depend on. By the
    /// first Render everything is there.
    ///
    /// An error rather than a fix: the layer is set on the prefab and code
    /// that silently disagreed with the inspector would be the next invisible
    /// bug. NetworkArenaBuilder writes the right one.
    private void CheckCollidersOnce()
    {
        collidersChecked = true;

        int hitLayers = data.Rules.HitLayers;

        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
        {
            if ((hitLayers & (1 << collider.gameObject.layer)) == 0)
                continue;

            if (collider.GetComponent<IHittable>() != null)
                continue;

            Debug.LogError(
                $"{name}: '{collider.name}' is on layer {collider.gameObject.layer}, which this "
                    + "weapon shoots, and it is not a hitbox. Every shot will stop on it and no "
                    + "damage will ever be applied. Put it on the Body layer (8).",
                this);
        }
    }

    public override void Render()
    {
        if (data == null || views == null)
            return;

        if (!collidersChecked)
            CheckCollidersOnce();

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
