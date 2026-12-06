using UnityEngine;

/*
 * Cyberware in the motor cortex: faster on your feet and higher off the
 * ground for as long as it is carried, and more of both while surged.
 *
 * This is the tech half of the model, and it is what proves the path Teleport
 * leaves untouched:
 *
 *   EssenceLocked    held for as long as this is *assigned*, used or not.
 *                    This is the thing that makes a loadout cost something
 *                    permanent. A body carrying this has a smaller pool for
 *                    everything else, for ever, which is exactly the trade
 *                    the design rests on: 25 locked drops the usable pool to
 *                    75 and Teleport from five casts to three.
 *
 * It costs no essence to *use*, per the manual: "techs do not require Essence
 * as magic does". What it costs is capacity, and — while surged — health.
 *
 * Nothing in the project exercises EssenceInvested any more, now that the
 * surge is paid for in health. That is fine and not a gap to paper over: the
 * loadout's "an investment has to be affordable" check still stands, and the
 * magic that reserves while active — Tree of Life, Strangle, Summon — is
 * what it was written for. Keeping a placeholder essence cost alive here
 * purely to exercise a code path would be the tail wagging the dog.
 *
 * The passive is applied in WhileAssigned rather than remembered. Every tick
 * resets the scales to neutral and each assigned ability scales them back in,
 * so unassigning this simply stops it and two abilities stack by multiplying.
 *
 * **The surge hurts you**, per the manual: "this surge of electrical activity
 * overloads reflex pathways and causes muscle necrosis, injuring and
 * potentially even killing the user." That is the whole reason it is
 * interesting, and it is why this is not simply a free speed boost you leave
 * switched on.
 *
 * Three things in that sentence, and all three are built:
 *
 *   per second, not per cast   "this surge ... overloads" describes a state
 *                              you are holding, not a moment. Charging on
 *                              activation would make the decision *whether*
 *                              to surge; charging per second makes it *how
 *                              long*, which is the better decision and the
 *                              one the manual describes.
 *   it can kill you            no floor and no refusal. Activating at 4 hp
 *                              kills you, and that is the design, not a bug.
 *                              The loadout handles it: CanAct() goes false
 *                              the moment the body is out, which stops
 *                              everything and releases the reserve, so a
 *                              surge cannot keep draining a corpse.
 *   only while activated       "a relatively painless procedure ... as long
 *                              as the tech is assigned". Carrying it costs
 *                              essence and no health. Only Sustain hurts.
 *
 * This used to invest 20 essence while surged. That was a placeholder put
 * there because Health was a hit counter and there was no way to take 15 off
 * someone; the manual says nothing about a surge costing essence, and techs
 * "do not require Essence as magic does". So the investment is gone and the
 * price is health, which is what it was always standing in for. The 25 it
 * **locks while assigned** is untouched — that is the tech trade and it is
 * real.
 *
 * Still missing: faster reload, because Marker has no magazine to speed up,
 * and the katana deflect, because there is no katana and no directional
 * damage reduction. Both join the list when weapons get a model.
 *
 * Not on the HUD: AbilitySlotTile draws essence costs in pips and has no way
 * to say "and six health a second". A tile showing this as free to use is now
 * true and incomplete. Worth a third row when a second ability costs health.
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

    [Tooltip("Health a second while the surge is running: the muscle necrosis. A first guess — three seconds costs about what one torso hit from the marker does. 0 turns it off.")]
    [SerializeField]
    private float surgeHealthPerSecond = 6f;

    /// Nothing to do but start: the surge has no effect of its own, it only
    /// changes what Sustain applies. Never refuses — the loadout has already
    /// checked there is enough essence to hold, and there is deliberately no
    /// health check, because the manual says this can kill you.
    public override bool Activate(ref AbilityContext context) => true;

    public override void WhileAssigned(ref AbilityContext context)
    {
        if (context.Movement == null)
            return;

        context.Movement.ScaleAbilitySpeed(passiveSpeedScale);
        context.Movement.ScaleAbilityJump(passiveJumpScale);
    }

    /// Stacks on top of WhileAssigned, which has already run this tick — so
    /// surged you are at 1.15 x 1.25 on your feet, not 1.25.
    public override void Sustain(ref AbilityContext context)
    {
        if (context.Movement != null)
        {
            context.Movement.ScaleAbilitySpeed(surgeSpeedScale);
            context.Movement.ScaleAbilityJump(surgeJumpScale);
        }

        if (surgeHealthPerSecond <= 0f || context.Combatant == null)
            return;

        Health health = context.Combatant.Health;
        if (health == null)
            return;

        // The necrosis. Scaled by the tick's delta, which arrives as an
        // argument rather than from Time.deltaTime, so this is already on the
        // right side of the netcode seam: Fusion hands Simulate its own
        // delta and nothing here changes.
        //
        // The cause is the body itself, which is honest — this is
        // self-inflicted — and reads correctly in the elimination log rather
        // than as "unknown".
        //
        // If it kills, nothing here has to react. CanAct() goes false next
        // tick, which calls StopEverything: the surge ends, the lock is
        // released and the scales are reset. ApplyDamage's return is ignored
        // for exactly that reason.
        health.ApplyDamage(surgeHealthPerSecond * context.DeltaTime, context.Combatant.gameObject);
    }
}
