using UnityEngine;

/*
 * Cyberware in the motor cortex: faster on your feet and higher off the
 * ground for as long as it is carried, and more of both while surged.
 *
 * This is the tech half of the model, and it is here mainly to exercise the
 * two reserve paths that Teleport leaves untouched:
 *
 *   EssenceLocked    held for as long as this is *assigned*, used or not.
 *                    This is the thing that makes a loadout cost something
 *                    permanent. A body carrying this has a smaller pool for
 *                    everything else, for ever, which is exactly the trade
 *                    the design rests on.
 *   EssenceInvested  held while the surge is *active*, returned when it ends.
 *
 * It costs no essence to *use*, per the manual: "techs do not require Essence
 * as magic does". What it costs is capacity.
 *
 * The passive is applied in WhileAssigned rather than remembered. Every tick
 * resets the scales to neutral and each assigned ability scales them back in,
 * so unassigning this simply stops it and two abilities stack by multiplying.
 *
 * MISSING, and deliberately so: the surge is supposed to hurt you — "this
 * surge of electrical activity overloads reflex pathways and causes muscle
 * necrosis, injuring and potentially even killing the user". That is the
 * whole reason it is interesting, and it cannot be built yet: Health is still
 * hit-count, so there is no way to take 15 off someone. Until the 100 HP
 * rewrite lands, the surge holds essence instead, which is a placeholder and
 * not the design. When HP arrives, move the price from Invested to health.
 *
 * Reload speed is the third thing the manual lists. Marker has no magazine or
 * reload to speed up, so there is nothing to scale; it joins the list when
 * weapons get one.
 */
[CreateAssetMenu(menuName = "Paintball/Abilities/Wired Reflexes")]
public class WiredReflexesAbility : AbilityData
{
    [Header("Carried")]
    [Tooltip("Movement speed while merely assigned. Modest: this is paid for in capacity, not in essence.")]
    [SerializeField]
    private float passiveSpeedScale = 1.15f;

    [Tooltip("Jump height while merely assigned. Applied to take-off speed, so height goes up with the square of it.")]
    [SerializeField]
    private float passiveJumpScale = 1.08f;

    [Header("Surged")]
    [Tooltip("Extra movement speed while the surge is running, on top of the carried bonus.")]
    [SerializeField]
    private float surgeSpeedScale = 1.25f;

    [Tooltip("Extra jump height while the surge is running, on top of the carried bonus.")]
    [SerializeField]
    private float surgeJumpScale = 1.12f;

    /// Nothing to do but start: the surge has no effect of its own, it only
    /// changes what Sustain applies. Never refuses — the loadout has already
    /// checked there is enough essence to hold.
    public override bool Activate(ref AbilityContext context) => true;

    public override void WhileAssigned(ref AbilityContext context)
    {
        if (context.Movement == null)
            return;

        context.Movement.ScaleAbilitySpeed(passiveSpeedScale);
        context.Movement.ScaleAbilityJump(passiveJumpScale);
    }

    /// Stacks on top of WhileAssigned, which has already run this tick.
    public override void Sustain(ref AbilityContext context)
    {
        if (context.Movement == null)
            return;

        context.Movement.ScaleAbilitySpeed(surgeSpeedScale);
        context.Movement.ScaleAbilityJump(surgeJumpScale);
    }
}
