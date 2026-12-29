using UnityEngine;

/*
 * A weapon that fires, and the shots it has in the air -- the un-networked
 * one, for TestArena.
 *
 * TestArena has no runner in it on purpose: it is where a mechanic gets
 * proved before it is asked to survive a wire. So this is a plain
 * MonoBehaviour over a plain array, and it has to keep working with nothing
 * networked anywhere and the SDK absent entirely.
 *
 * Everything that decides what a shot does lives in ProjectileSim and is
 * shared with the networked marker. What is left here is the adapter: a step
 * counter standing in for the tick, a FixedUpdate to drive it, and the array
 * the shots sit in. NetMarker is the same adapter over a NetworkArray and the
 * real tick, which is why Simulate takes the tick as an argument rather than
 * asking anything for it.
 */
public class Marker : MonoBehaviour
{
    [SerializeField]
    private WeaponData data;
    public WeaponData Data => data;

    [Required]
    [SerializeField]
    private Transform muzzle;

    [Tooltip("Where the visible balls come from. Only the view: the shots fly whether or not there is a ball spare to draw them with.")]
    [SerializeField, Required]
    private PaintballPool pool;

    [SerializeField]
    private GameObject owner;

    [Tooltip("How many of this marker's shots can be in the air at once. A hard ceiling on purpose: under Fusion this is the size of a networked buffer, so it has to be a number and not a list that grows. Keep it above shotsPerSecond x maxLifetime, or a burst into open air runs out of slots.")]
    [SerializeField]
    private int maxShotsInFlight = 32;

    /// Every shot this marker has in the air. The array is the only state
    /// there is: an occupied slot holds a trajectory, and where the shot
    /// currently is comes from the tick. Fixed length, because the networked
    /// version of it has to be.
    private Shot[] shots;

    private ShotViews views;

    /// The tick, as far as TestArena is concerned.
    ///
    /// Starting at 1 rather than 0 is load-bearing: Shot uses a FireTick of
    /// zero to mean an empty slot, so nothing may ever be fired on tick 0.
    private int tick = 1;

    /// When the trigger may next fire, as an absolute time. Written only when
    /// a shot goes; see ProjectileSim.TryFire.
    private float nextFireTime;

    /// The trigger as the state machine last set it, and whether it was held
    /// at any point since the last step.
    ///
    /// Both, because they answer different questions. The level is what an
    /// automatic weapon fires on; the latch is what stops a tap shorter than
    /// one fixed step being dropped entirely, which it would be, since the
    /// states set the trigger from Update and set it back to false there too.
    /// Fusion delivers the same bits in its tick input, so the latch goes
    /// away with the adapter -- the same arrangement AbilityLoadout uses, for
    /// the same reason.
    [Tooltip("Optional. What the body is holding, which decides whether the trigger does anything at all. Without it this fires whatever `data` says, which is how every body behaved before the katana.")]
    [SerializeField]
    private WeaponSlots slots;

    private bool triggerHeld;
    private bool triggerLatched;

    public void SetTrigger(bool held)
    {
        triggerHeld = held;
        if (held)
            triggerLatched = true;
    }

    /// How many of this marker's shots are in the air. For the debug HUD and
    /// for tests; nothing in the simulation needs it.
    public int ShotsInFlight
    {
        get
        {
            if (shots == null)
                return 0;

            int count = 0;
            for (int i = 0; i < shots.Length; i++)
            {
                if (shots[i].Occupied)
                    count++;
            }
            return count;
        }
    }

    private void Awake()
    {
        if (pool == null)
        {
            Debug.LogError($"{name}: Marker requires a PaintballPool reference.", this);
            enabled = false;
            return;
        }

        int capacity = Mathf.Max(1, maxShotsInFlight);
        shots = new Shot[capacity];
        views = new ShotViews(pool, capacity);

        WarnIfBufferTooSmall(capacity);
    }

    private void OnDisable()
    {
        if (shots != null)
        {
            for (int i = 0; i < shots.Length; i++)
                shots[i] = default;
        }

        views?.HideAll();
    }

    // ------------------------------------------------------------- adapter

    private void FixedUpdate()
    {
        bool held = triggerHeld || triggerLatched;
        triggerLatched = false;

        Simulate(held, tick, Time.fixedDeltaTime);
        tick++;
    }

    // ---------------------------------------------------------- simulation

    /// One tick: resolve whatever lands this tick, then let the trigger add a
    /// shot if it may, then put the balls where the shots are.
    public void Simulate(bool triggerIsHeld, int atTick, float deltaTime)
    {
        if (data == null || shots == null)
            return;

        ShotRules rules = data.Rules;

        StepShots(atTick, deltaTime, rules);
        StepTrigger(triggerIsHeld, atTick, deltaTime);
        DrawShots(atTick, deltaTime, rules);
    }

    private void StepShots(int atTick, float deltaTime, in ShotRules rules)
    {
        for (int i = 0; i < shots.Length; i++)
        {
            Shot shot = shots[i];
            if (!shot.Occupied)
                continue;

            if (ProjectileSim.Expired(shot, atTick, deltaTime, rules.Lifetime))
            {
                shots[i] = default;
                continue;
            }

            if (!ProjectileSim.StepHits(shot, atTick, deltaTime, rules, transform, out RaycastHit hit))
                continue;

            PaintballHit info = ProjectileSim.Describe(shot, hit, data, owner);

            if (hit.collider.TryGetComponent(out IHittable hittable))
                hittable.TakeHit(info);

            EventBus<PaintballHit>.Raise(info);
            shots[i] = default;
        }
    }

    private void StepTrigger(bool triggerIsHeld, int atTick, float deltaTime)
    {
        if (!triggerIsHeld)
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

        // Time derived from the tick rather than read from a clock, so this
        // behaves the same here as it will under a runner.
        float simulationTime = atTick * deltaTime;
        if (!ProjectileSim.TryFire(ref nextFireTime, simulationTime, data.ShotsPerSecond))
            return;

        int slot = FreeSlot();
        if (slot < 0)
            return;

        shots[slot] = ProjectileSim.Spawn(muzzle.position, muzzle.rotation, data, atTick);

        EventBus<ShotFired>.Raise(
            new ShotFired
            {
                Origin = muzzle.position,
                Shooter = owner,
                ShooterTeam = Team.TeamOf(owner),
            }
        );
    }

    /// Put each ball where its shot is, and hand back the ones with no shot.
    ///
    /// Drawing is separate from stepping because a shot's position is derived
    /// rather than stored: there is nothing to read off the simulation, so
    /// the view is computed from the same closed form at whatever moment it
    /// is wanted. In NetMarker that is Render, every frame, on every machine.
    private void DrawShots(int atTick, float deltaTime, in ShotRules rules)
    {
        for (int i = 0; i < shots.Length; i++)
        {
            if (shots[i].Occupied)
                views.Show(i, ProjectileSim.PositionAt(shots[i], atTick, deltaTime, rules.Gravity));
            else
                views.Hide(i);
        }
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
        for (int i = 0; i < shots.Length; i++)
        {
            if (!shots[i].Occupied)
                return i;
        }
        return -1;
    }

    /// A full buffer drops shots, and it would do it silently -- the trigger
    /// still clicks and nothing appears. So say so once at startup, with the
    /// numbers, rather than per shot in a hot path.
    ///
    /// The marker's own numbers make this close: 8 shots a second with a 3
    /// second lifetime is 24 in the air before the oldest expires, which a
    /// ceiling of 16 would not have held. Nothing noticed because almost
    /// every shot hits something inside a 58 m arena long before its
    /// lifetime runs out -- firing at the sky is what would have found it.
    private void WarnIfBufferTooSmall(int capacity)
    {
        if (data == null || data.ShotsPerSecond <= 0f || data.MaxLifetime <= 0f)
            return;

        int needed = Mathf.CeilToInt(data.ShotsPerSecond * data.MaxLifetime);
        if (capacity >= needed)
            return;

        Debug.LogWarning(
            $"{name}: maxShotsInFlight is {capacity} but {data.name} fires "
                + $"{data.ShotsPerSecond}/s for {data.MaxLifetime}s, which is {needed} "
                + "in the air at once. A sustained burst that hits nothing will drop shots.",
            this);
    }
}
