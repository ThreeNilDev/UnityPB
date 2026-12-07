using UnityEngine;

/*
 * How much damage a body has left in it.
 *
 * This was a hit counter — maxHits, hitsTaken, and one hit killed. It is now
 * 100 points with per-weapon damage and per-zone multipliers, which is the
 * design decision in CLAUDE.md and the thing six of the remaining abilities
 * and all four character types were waiting on: there is no "frail" type and
 * no healing worth having while every body dies to exactly one of everything.
 *
 * Three ways in, and the split between them is the point:
 *
 *   TakeHit(hit, zone)   a shot. Checks friendly fire, applies the zone
 *                        multiplier to the damage the shot already carries,
 *                        and is the IHittable entry point Hitbox forwards to.
 *   ApplyDamage(...)     damage with no shot behind it: a fall, an ability's
 *                        self-injury, a hazard. No team check, because there
 *                        is no shooter to have a team — the cause may well be
 *                        the victim.
 *   Eliminate(...)       straight to zero, cause optional. OutOfBounds uses
 *                        this and must keep working.
 *
 * TakeHit therefore owns the friendly-fire rule and ApplyDamage owns the
 * arithmetic, rather than the other way round. Putting the team check lower
 * down would make Wired Reflexes' surge refuse to hurt its own caster, which
 * is precisely what that ability is supposed to do.
 *
 * Health is not a simulation of anything: it holds a number and raises one
 * event. Nothing here reads Unity time, rolls anything random, or allocates,
 * so it ports to FixedUpdateNetwork with `current` becoming [Networked] and
 * no other change.
 */
public class Health : MonoBehaviour, IHittable
{
    [Tooltip("Points of damage this body can take. 100 is the design's baseline; the character types will scale it when MetatypeData exists.")]
    [SerializeField]
    private float maxHealth = 100f;

    [Tooltip("Per-zone multipliers. Optional: without one, every zone counts the same, which is what a hand-built scene should do rather than take no damage at all.")]
    [SerializeField]
    private DamageSettings damage;

    [Tooltip("Whether shots from your own team hurt you. Off: a teammate's fire passes through.")]
    [SerializeField]
    private bool friendlyFire = false;

    private float current;
    private bool isEliminated;

    /// Set in Awake as well as ResetHealth, because a body that is never put
    /// through a round start — a dummy in a test room, anything spawned by
    /// hand — would otherwise begin on zero and die to the first scratch.
    private void Awake()
    {
        current = maxHealth;
    }

    public bool IsEliminated => isEliminated;

    public float Max => maxHealth;

    /// Never below zero, so a HUD can print it without clamping.
    public float Current => current;

    /// 0 to 1, for anything that draws a bar. Guarded against a maxHealth of
    /// 0, which is a misconfiguration rather than an invincible body.
    public float Fraction => maxHealth > 0f ? Mathf.Clamp01(current / maxHealth) : 0f;

    public void ResetHealth()
    {
        current = maxHealth;
        isEliminated = false;
    }

    // ---- the seam the networking uses, and nothing else should ----
    //
    // Health owns the rules; it does not insist on owning the storage. Under
    // Fusion the host runs the rules and NetHealth copies the result into
    // [Networked] state, which every client then copies back in here. That is
    // the whole of the port: no rule is duplicated and no arithmetic moves.
    //
    // Deliberately a pair of explicit methods rather than public setters on
    // Current and IsEliminated. Writing health without going through TakeHit,
    // ApplyDamage or Heal is something exactly one component should ever do,
    // and a method named WriteState is hard to call by accident while
    // `health.Current = 50` is not.
    //
    // Nothing in TestArena calls either of these: with no runner in the scene
    // `current` is simply a field, which is the point of keeping Health a
    // plain MonoBehaviour.

    /// The whole of this body's mutable state.
    public void ReadState(out float points, out bool eliminated)
    {
        points = current;
        eliminated = isEliminated;
    }

    /// Replace it wholesale, raising nothing. A client is being told what the
    /// host already decided, so re-running the rules here would double the
    /// damage and re-raise an elimination that has been raised once already.
    public void WriteState(float points, bool eliminated)
    {
        current = points;
        isEliminated = eliminated;
    }

    /// IHittable. A hit with no zone named counts as a torso hit, which is
    /// the baseline multiplier, so an unzoned hit does exactly the weapon's
    /// damage.
    public void TakeHit(PaintballHit hit)
    {
        TakeHit(hit, HitZone.Torso);
    }

    public void TakeHit(PaintballHit hit, HitZone zone)
    {
        if (isEliminated)
            return;

        if (!friendlyFire && !Team.AreEnemies(Team.TeamOf(hit.Shooter), Team.TeamOf(gameObject)))
            return;

        // The shot arrives already discounted for range; the zone is the part
        // only this end knows. Keeping the two multiplications apart is what
        // lets the hit be logged as "18 at 34 m, head" rather than one number
        // with no account of where it came from.
        ApplyDamage(DamageSettings.Scale(damage, hit.Damage, zone), hit.Shooter, zone);
    }

    /// Damage from anything that is not a shot. Returns whether this call was
    /// the one that eliminated the body, so a caller can react without having
    /// to compare IsEliminated before and after.
    ///
    /// No zone multiplier is applied here — the amount is taken as final.
    /// A fall does not hit you in the head, and an ability that costs its
    /// caster health means that much health, not that much times wherever its
    /// own hitbox happens to be.
    public bool ApplyDamage(float amount, GameObject cause, HitZone zone = HitZone.Torso)
    {
        if (isEliminated || amount <= 0f)
            return false;

        current -= amount;
        if (current > 0f)
            return false;

        current = 0f;
        return Eliminate(cause, zone);
    }

    /// Healing, which has no source in the design but abilities, pickups and
    /// teammates — there is no passive regeneration, by decision. Will not
    /// revive a body that is already out: coming back is the downed/revive
    /// system's job, not a side effect of being healed.
    public float Heal(float amount)
    {
        if (isEliminated || amount <= 0f)
            return 0f;

        float before = current;
        current = Mathf.Min(maxHealth, current + amount);
        return current - before;
    }

    /// Out, with no shot behind it. `cause` may be null, which every handler
    /// already reads as "unknown". Returns whether this call did it, so a
    /// body already out can be moved without a second event going out.
    public bool Eliminate(GameObject cause, HitZone zone = HitZone.Torso)
    {
        if (isEliminated)
            return false;

        isEliminated = true;
        current = 0f;

        EventBus<PlayerEliminated>.Raise(
            new PlayerEliminated
            {
                Victim = gameObject,
                Shooter = cause,
                Zone = zone,
            });

        return true;
    }
}
