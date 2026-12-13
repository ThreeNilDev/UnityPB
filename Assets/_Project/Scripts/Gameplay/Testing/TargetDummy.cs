using UnityEngine;

/*
 * A standing body that does nothing but be shot, and remembers what happened
 * to it. The readout half is RangeBoard; this is the record it reads.
 *
 * Why this can exist with no new flag anywhere. A dummy has to be shootable
 * by everyone and counted by nothing, and the team rules already say exactly
 * that for TeamId.None: AreEnemies treats None as hostile to both sides, so
 * every shot lands, while RoundManager skips None when it builds the roster
 * and ignores an elimination from outside it. So a dummy is a body on no
 * team, and free roam, the winner check and the round clock never see it.
 * CLAUDE.md used to say this needed a dummy flag or its own scene; it needed
 * neither.
 *
 * What it does NOT do is work out the damage itself. Both markers call
 * IHittable.TakeHit before they raise PaintballHit, so by the time this hears
 * the event Health has already settled the number, and the drop in Health.
 * Current *is* the damage that was applied — falloff, zone multiplier,
 * friendly fire and all. Recomputing it from DamageSettings would be a second
 * opinion that could disagree with the body's own, which is the one thing a
 * test instrument must never do.
 *
 * Test-room furniture, not gameplay: it reads Time.deltaTime for its reset
 * countdown and is not meant to survive a port to FixedUpdateNetwork.
 */
[RequireComponent(typeof(Health))]
public class TargetDummy : MonoBehaviour
{
    [Tooltip("Seconds after being eliminated before it stands back up. 0 leaves it down until something else resets it.")]
    [SerializeField]
    private float resetDelay = 3f;

    private Health health;

    // What Health read last time we looked. The difference across a hit is
    // the damage that hit did.
    private float previous;
    private float downFor;

    /// Bumped on every hit that took something off, so a readout can watch one
    /// number instead of subscribing to anything.
    public int Hits { get; private set; }

    public HitZone LastZone { get; private set; }
    public float LastDamage { get; private set; }
    public float LastDistance { get; private set; }
    public Vector3 LastPoint { get; private set; }
    public float TotalDamage { get; private set; }

    /// Hits per zone, indexed by HitZone. Append-only enum, so a plain array
    /// indexed by it is safe here in a way a serialised one would not be.
    private readonly int[] perZone = new int[4];

    public int HitsOn(HitZone zone) => perZone[(int)zone];
    public Health Health => health;

    private void Awake()
    {
        health = GetComponent<Health>();
        previous = health.Current;
    }

    private void OnEnable() => EventBus<PaintballHit>.Subscribe(OnHit);

    private void OnDisable() => EventBus<PaintballHit>.Unsubscribe(OnHit);

    private void Update()
    {
        // Healed or reset by something else — a round start does this to every
        // body, dummy included. Resync rather than report a negative hit.
        if (health.Current > previous)
            previous = health.Current;

        if (!health.IsEliminated)
        {
            downFor = 0f;
            return;
        }

        if (resetDelay <= 0f)
            return;

        downFor += Time.deltaTime;
        if (downFor >= resetDelay)
            Stand();
    }

    /// Back on its feet with full health. Leaves the tally alone: how many
    /// shots it took to put it down is usually the thing being measured.
    public void Stand()
    {
        health.ResetHealth();
        previous = health.Current;
        downFor = 0f;
    }

    public void ResetTally()
    {
        Hits = 0;
        TotalDamage = 0f;
        LastDamage = 0f;
        LastDistance = 0f;
        for (int i = 0; i < perZone.Length; i++)
            perZone[i] = 0;
        Stand();
    }

    private void OnHit(PaintballHit hit)
    {
        if (hit.Target == null || !hit.Target.transform.IsChildOf(transform))
            return;

        float applied = previous - health.Current;
        previous = health.Current;

        // Zero means the body refused it: already out, or a team rule. Not a
        // hit worth reporting, and reporting it as 0 damage would read as a
        // bug in the weapon rather than as nothing having happened.
        if (applied <= 0f)
            return;

        // The hitbox that was struck is the only thing that knows which zone
        // it was, and it is exactly what the cast reported as the target.
        LastZone = hit.Target.TryGetComponent(out Hitbox box) ? box.Zone : HitZone.Torso;
        LastDamage = applied;
        LastDistance = hit.Distance;
        LastPoint = hit.Point;
        TotalDamage += applied;
        perZone[(int)LastZone]++;
        Hits++;
    }
}
