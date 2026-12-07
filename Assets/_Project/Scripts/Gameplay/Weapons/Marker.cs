using UnityEngine;

/*
 * A weapon that fires, and the shots it has in the air.
 *
 * The shots are data in an array on this component rather than a GameObject
 * each: that is the decision, and the reason is that a NetworkObject per
 * paintball is the quickest thing to get working and a known scaling trap
 * once the marker is automatic and mobile is a target. Under Fusion the
 * array becomes a [Networked] buffer on the shooter and that is why it lives
 * here -- the weapon is the one thing that knows a shot's damage, its
 * falloff and how fat it is, and none of that has to be networked per shot.
 *
 * Simulate(triggerHeld, deltaTime) is the whole of the gameplay. It takes its
 * input and its delta as arguments, reads no Unity time and rolls nothing,
 * which is what lets the same code be called from FixedUpdateNetwork later
 * with the tick's buttons and Runner.DeltaTime. FixedUpdate below it is the
 * adapter and is what gets deleted then.
 *
 * TestArena has no runner in it on purpose: it is where a mechanic gets
 * proved before it is asked to survive a wire. So this must keep working
 * with nothing networked anywhere, which is why it is a MonoBehaviour and
 * why the shot buffer is a plain array.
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

    /// Every shot this marker has in the air. This array is the only state
    /// there is -- a slot with TimeLeft above zero is a live shot, and
    /// anything else is a free slot. Fixed length, because the networked
    /// version of it has to be.
    private Shot[] shots;

    /// The ball the player is shown for each shot, or null for a shot with
    /// no ball spare. Parallel to `shots` and deliberately not part of it:
    /// the view is local, the shot is not.
    private Paintball[] views;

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
    private bool triggerHeld;
    private bool triggerLatched;

    /// Seconds until the next shot is allowed, counted down from the step's
    /// delta rather than compared against Time.time. A clock reading is the
    /// one thing a re-run tick cannot reproduce, and the fire rate has to
    /// come out the same on a re-run as it did the first time.
    private float cooldown;

    /// Which shot this is, and the only input to its spread. A plain counter
    /// here; under Fusion it is the tick, so re-running a tick re-fires the
    /// same shot rather than a fresh one.
    private int shotSeed;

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
                if (shots[i].InFlight)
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
        views = new Paintball[capacity];

        WarnIfBufferTooSmall(capacity);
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

    private void OnDisable() => ClearAll();

    // ------------------------------------------------------------- adapter

    private void FixedUpdate()
    {
        bool held = triggerHeld || triggerLatched;
        triggerLatched = false;
        Simulate(held, Time.fixedDeltaTime);
    }

    // ---------------------------------------------------------- simulation

    /// One step: move everything in the air and resolve whatever lands, then
    /// let the trigger add a shot if it may.
    public void Simulate(bool triggerIsHeld, float deltaTime)
    {
        if (data == null || shots == null)
            return;

        // Move what is already up before letting the trigger add to it, so a
        // shot fired this step starts moving next step rather than getting a
        // part-step whose size would depend on where in the step the trigger
        // happened to be read. One step at the muzzle is a step nobody can
        // see; a part-step is a shot that flies differently depending on
        // timing, which is the thing this whole file exists to rule out.
        StepShots(deltaTime);
        StepTrigger(triggerIsHeld, deltaTime);
    }

    private void StepTrigger(bool triggerIsHeld, float deltaTime)
    {
        cooldown -= deltaTime;
        if (!triggerIsHeld || cooldown > 0f || data.ShotsPerSecond <= 0f)
            return;

        float interval = 1f / data.ShotsPerSecond;

        // Add the interval rather than assigning it, so the fraction of a
        // step left over is carried and the rate comes out right instead of
        // being rounded up to a whole step every time. The floor bounds the
        // debt to one interval: without it, a step longer than the interval
        // would leave the marker owing shots it then fires in a burst after
        // the trigger is already released.
        cooldown = Mathf.Max(cooldown, -interval) + interval;

        Fire();
    }

    private void StepShots(float deltaTime)
    {
        ShotRules rules = data.Rules;

        for (int i = 0; i < shots.Length; i++)
        {
            if (!shots[i].InFlight)
                continue;

            // Copied out, stepped, written back. Not for any reason today --
            // an array element could be passed by ref directly -- but because
            // a Fusion NetworkArray has to be read and written this way, and
            // the two lines are what keeps this loop the same on both sides
            // of the port.
            Shot shot = shots[i];
            ShotOutcome outcome = ProjectileSim.Step(ref shot, rules, deltaTime, out RaycastHit hit);
            shots[i] = shot;

            if (outcome == ShotOutcome.Hit)
                ReportHit(shot, hit);

            if (outcome == ShotOutcome.Flying)
                views[i]?.MoveTo(shot.Position);
            else
                ReleaseView(i);
        }
    }

    private void ReportHit(in Shot shot, in RaycastHit hit)
    {
        float distance = Vector3.Distance(shot.Origin, hit.point);

        var hitInfo = new PaintballHit
        {
            Point = hit.point,
            Normal = hit.normal,
            Target = hit.collider.gameObject,
            Shooter = owner,
            Distance = distance,

            // Falloff is the weapon's business and is applied here, where the
            // distance is known. The hit zone's multiplier is not: Health
            // applies that, being the only thing told which hitbox was
            // struck. Without a weapon the shot does nothing, which shows up
            // in testing rather than being silently lethal.
            Damage = data.DamageAt(distance),
        };

        if (hit.collider.TryGetComponent(out IHittable hittable))
            hittable.TakeHit(hitInfo);

        EventBus<PaintballHit>.Raise(hitInfo);
    }

    private void Fire()
    {
        int slot = FreeSlot();
        if (slot < 0)
            return;

        // Deterministic, not rolled: see WeaponSpread. TestArena has no
        // runner in it, but it is where the mechanic is proved, so it fires
        // the same shot the networked marker will.
        Quaternion spread = WeaponSpread.Rotation(data.SpreadDegrees, shotSeed);
        shotSeed++;
        Vector3 direction = muzzle.rotation * spread * Vector3.forward;

        shots[slot] = new Shot
        {
            Position = muzzle.position,
            Origin = muzzle.position,
            Velocity = direction * data.MuzzleVelocity,
            TimeLeft = data.MaxLifetime,
        };

        TakeView(slot);

        EventBus<ShotFired>.Raise(
            new ShotFired
            {
                Origin = muzzle.position,
                Shooter = owner,
                ShooterTeam = Team.TeamOf(owner),
            }
        );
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
            if (!shots[i].InFlight)
                return i;
        }
        return -1;
    }

    // ------------------------------------------------------------ the view

    private void TakeView(int slot)
    {
        if (views[slot] != null || pool == null || !pool.IsReady)
            return;

        Paintball ball = pool.Get();
        if (ball == null)
            return;

        views[slot] = ball;
        ball.MoveTo(shots[slot].Position);
    }

    private void ReleaseView(int slot)
    {
        Paintball ball = views[slot];
        if (ball == null)
            return;

        // Cleared before the release, so a slot can never hand the same ball
        // back twice. A double return is the nasty pooling bug where two
        // shots end up sharing one ball.
        views[slot] = null;

        // The pool check is for teardown. OnDisable runs on destruction too,
        // and the pool may already be gone by then -- calling into a
        // destroyed MonoBehaviour throws. Losing the balls at that point
        // costs nothing, since the pool is going with them.
        if (pool != null)
            pool.Release(ball);
    }

    private void ClearAll()
    {
        if (shots == null)
            return;

        for (int i = 0; i < shots.Length; i++)
        {
            shots[i].TimeLeft = 0f;
            ReleaseView(i);
        }
    }
}
