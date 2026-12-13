using UnityEngine;

/*
 * The essence pool: one per body, and the only thing that limits how often
 * abilities can be used.
 *
 * There is deliberately no cooldown anywhere in this system, and no field for
 * one. Cost against regeneration is the entire limiter, which is what lets a
 * frail high-essence type cast back to back where a tanky low-essence one
 * cannot. A cooldown would flatten that: every type would get the same rhythm
 * whatever their pool, and the thing that pays for being made of paper would
 * be gone. If an ability turns out to need holding back, the lever is its cost
 * or the caster's regen, not a timer.
 *
 * Three numbers, which is what the original showed as three bands on the HUD:
 *
 *   Available   what can be spent right now
 *   Depleted    what has been spent, filling back toward the ceiling
 *   Reserved    what is not yours to spend at all
 *
 * Reserved has two sources that differ only in when they apply. A tech locks
 * essence while it is merely *assigned*; a magic ability invests essence while
 * it is *active*. Both lower the ceiling the pool fills to, so a heavy loadout
 * costs you capacity permanently rather than costing you a wait — which is the
 * trade-off that makes choosing a loadout interesting before a shot is fired.
 * That is why reserve is a number here and not a flag on the ability.
 *
 * Capacity and regen are per type (the four types differ structurally here:
 * most essence but very slow regen, least essence, no tech penalty, and so
 * on). They are serialised on the component for now and will move to the type
 * data when that exists.
 *
 * This is simulation. Nothing in it reads Time or Random, and Regenerate takes
 * its own delta, so under Fusion these become [Networked] properties stepped
 * from FixedUpdateNetwork with Runner.DeltaTime and nothing else changes.
 */
public class Essence : MonoBehaviour
{
    [Tooltip("The whole pool, before anything is reserved. Per type later.")]
    [SerializeField]
    private float capacity = 100f;

    [Tooltip("Refilled per second, toward the ceiling rather than toward capacity.")]
    [SerializeField]
    private float regenPerSecond = 12f;

    /// Guards the comparison in CanAfford only. An ability costing exactly what
    /// is in the pool must be castable, and float arithmetic on the way to a
    /// full pool does not land on the capacity exactly.
    private const float Epsilon = 0.0001f;

    private float available;
    private float locked;
    private float invested;
    private float regenScale = 1f;

    public float Capacity => capacity;
    public float Available => available;
    public float Locked => locked;
    public float Invested => invested;
    public float Reserved => locked + invested;

    /// What the pool fills to. Not capacity: whatever is reserved is simply
    /// not there to be refilled.
    public float Ceiling => Mathf.Max(0f, capacity - Reserved);

    /// Spent and not yet back. The middle band on the HUD.
    public float Depleted => Mathf.Max(0f, Ceiling - available);

    public float RegenPerSecond => regenPerSecond * regenScale;

    private void Awake() => ResetPool();

    /// Full again. Called on spawn and at round start, alongside
    /// Health.ResetHealth.
    ///
    /// Reserves are deliberately left alone: they are owned by the loadout,
    /// which knows what is assigned and what is running, and it pushes them
    /// back in every tick. Clearing them here would briefly disagree with the
    /// loadout and hand the player capacity they have not got.
    public void ResetPool()
    {
        regenScale = 1f;
        available = Ceiling;
    }

    public void SetLocked(float amount)
    {
        locked = Mathf.Max(0f, amount);
        ClampToCeiling();
    }

    public void SetInvested(float amount)
    {
        invested = Mathf.Max(0f, amount);
        ClampToCeiling();
    }

    /// A multiplier on regeneration from whatever is assigned — some abilities
    /// slow the pool right down while carried, which is their real price.
    public void SetRegenScale(float scale) => regenScale = Mathf.Max(0f, scale);

    public bool CanAfford(float amount) => amount <= available + Epsilon;

    /// Take essence out. Returns false and takes nothing if it is not there,
    /// so a caller can test and spend in one step.
    public bool Spend(float amount)
    {
        if (!CanAfford(amount))
            return false;

        available = Mathf.Max(0f, available - amount);
        return true;
    }

    /// Put essence back. For an ability that took its cost and then found it
    /// could not run — teleport with nowhere to land. Being charged for
    /// something that visibly did not happen is the worst version of this.
    public void Refund(float amount) => available = Mathf.Min(Ceiling, available + amount);

    /// Client side: the host's figure for what is in the pool.
    ///
    /// Clamped to this body's own ceiling rather than trusted outright. The
    /// client works the ceiling out for itself from what is assigned and
    /// running -- see AbilityLoadout.WriteActiveMask -- so the two agree, and
    /// if they ever disagree the local ceiling is the one the local HUD is
    /// drawing against.
    public void WriteAvailable(float amount) => available = Mathf.Clamp(amount, 0f, Ceiling);

    public void Regenerate(float deltaTime)
    {
        if (available >= Ceiling)
        {
            available = Ceiling;
            return;
        }

        available = Mathf.Min(Ceiling, available + RegenPerSecond * deltaTime);
    }

    /// Reserving more than is free has to come out of what is in hand, or
    /// reserved essence could be spent by being ignored.
    private void ClampToCeiling() => available = Mathf.Min(available, Ceiling);
}
