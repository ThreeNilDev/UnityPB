using UnityEngine;

/*
 * One ability, as an asset: what it costs and what it does.
 *
 * Adding an ability should be a new subclass and a new asset, and nothing
 * else. The loadout does not know what any particular ability is, so nothing
 * here grows a switch as the other eleven arrive.
 *
 * The three essence numbers are separate because they are paid at three
 * different moments, and the original drew the distinction sharply:
 *
 *   EssenceCost      spent on each use. Magic pays this; tech does not.
 *   EssenceInvested  reserved for as long as the ability is *active*, and
 *                    returned when it ends. The manual calls this an
 *                    investment and names which abilities require one.
 *   EssenceLocked    reserved for as long as the ability is merely *assigned*,
 *                    whether or not it is ever used. This is tech's price, and
 *                    the reason one type that pays no lock at all is a real
 *                    design position rather than a bigger number.
 *
 * There is no cooldown field, and adding one would be a design change rather
 * than a feature: see Essence.
 *
 * NEVER store per-body state on a subclass. This asset is shared by every body
 * that has it assigned, on both teams. Activate and Sustain are handed an
 * AbilityContext and must work only through it; anything that has to persist
 * belongs in AbilityLoadout, which has one instance per body.
 */
public abstract class AbilityData : ScriptableObject
{
    [Tooltip("Shown on the HUD and in the buy menu. Falls back to the asset's name.")]
    [SerializeField]
    private string displayName;

    [SerializeField]
    private AbilityKind kind = AbilityKind.Magic;

    [Header("Essence")]
    [Tooltip("Spent on every use. Against the caster's regen, this alone sets how often it can be used.")]
    [SerializeField]
    private float essenceCost = 8f;

    [Tooltip("Reserved while active and given back when it ends. Sustained abilities only.")]
    [SerializeField]
    private float essenceInvested;

    [Tooltip("Reserved for as long as this is assigned, used or not. Tech's price.")]
    [SerializeField]
    private float essenceLocked;

    [Tooltip("Multiplies the carrier's essence regen while assigned. 1 is no effect; below 1 is a real cost for carrying it.")]
    [SerializeField]
    private float assignedRegenScale = 1f;

    [Tooltip("Runs until switched off, rather than firing once. A second press ends it and costs nothing.")]
    [SerializeField]
    private bool sustained;

    [Tooltip("Sustained only. Seconds before it switches itself off. 0 runs until the player presses the key again.")]
    [SerializeField]
    private float duration;

    [Header("Presentation")]
    [Tooltip("Which effect AbilityEffects plays for this. Nothing in the simulation reads it, so changing it cannot change the game.")]
    [SerializeField]
    private AbilityLook look = AbilityLook.None;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public AbilityKind Kind => kind;
    public float EssenceCost => essenceCost;
    public float EssenceInvested => essenceInvested;
    public float EssenceLocked => essenceLocked;
    public float AssignedRegenScale => assignedRegenScale;
    public bool Sustained => sustained;

    /// Presentation only, and safe to read from anywhere: it is a constant on
    /// a shared asset, the same on every machine, and nothing writes it at
    /// runtime. See AbilityLook.
    public AbilityLook Look => look;

    /// How long a sustained ability runs before ending itself, or 0 for "as
    /// long as you like".
    ///
    /// A timed burst and a toggle are genuinely different abilities, not one
    /// with a convenience on top: a toggle is a stance you take, and a burst
    /// is a thing you spend. Which one something is follows from how it is
    /// paid for. Anything charged once, up front, needs a duration or it is
    /// a one-off payment for a permanent effect; anything that costs per
    /// second limits itself and does not.
    public float Duration => duration;

    /// Do the thing. The cost has already been taken when this is called.
    ///
    /// Return false to refuse — teleport with nowhere to land, say — and the
    /// cost is handed straight back. Refusing is not failure: it is how an
    /// ability declines to charge for something that did not visibly happen.
    ///
    /// Must be deterministic: no Time, no UnityEngine.Random, nothing read off
    /// the frame. Everything it needs is in the context.
    public abstract bool Activate(ref AbilityContext context);

    /// Called every tick for as long as this is assigned, whether or not it
    /// has ever been used. This is where a tech's passive lives: the manual
    /// is explicit that "some abilities provide additional passive benefits
    /// simply by being assigned".
    ///
    /// Apply effects here rather than remembering them. The tick resets the
    /// things abilities can scale back to neutral before calling this, so a
    /// passive is re-applied every tick and simply stops when the ability is
    /// unassigned. Nothing to undo, nothing to get stuck on.
    public virtual void WhileAssigned(ref AbilityContext context) { }

    /// Called every tick while a sustained ability is running, after the cost
    /// of starting it has been paid. Ignored by one-shot abilities.
    public virtual void Sustain(ref AbilityContext context) { }

    /// Called when a sustained ability stops, however it stops: switched off,
    /// the caster eliminated, or the round reset. The investment is returned
    /// by the loadout either way, so this is only for undoing what Activate
    /// did to the world.
    public virtual void Deactivate(ref AbilityContext context) { }
}
