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
 * **The surge hurts you.** Three sources, and together they pin it down:
 *
 *   the manual   "this surge of electrical activity overloads reflex
 *                pathways and causes muscle necrosis, injuring and
 *                potentially even killing the user."
 *   the wiki     "Activating Wired Reflexes enhances all these effects, but
 *                deals damage somewhat less than a single pistol shot would
 *                inflict."
 *   IGN          "allows you to sacrifice some health for a short burst of
 *                speed."
 *
 * So: **one payment, on activation, for one burst** — not a drain per
 * second. I built the drain first on the manual alone, reading "this surge
 * ... overloads" as an ongoing state; the other two are explicit that it is
 * a single cost, and "somewhat less than a single pistol shot" is a number.
 * The marker does 20, so this is 15.
 *
 * **It can kill you.** No floor and no refusal: surging at 10 hp kills you,
 * which is the manual's "potentially even killing the user". A flat cost
 * gets that for free — it does not need a drain, only the absence of a
 * safety check. The loadout needs no new code either: CanAct() goes false
 * the moment a body is out, which stops everything and releases the lock,
 * so nothing keeps running on a corpse.
 *
 * **Hence the duration.** A one-off payment for an effect that lasts until
 * you switch it off is a permanent boost for 15 health, which is not a
 * trade. IGN's "short burst" is the shape, so the surge runs 5 seconds and
 * ends itself. That 5 is the one number here nobody has sourced — the cost
 * is from the wiki, the fact that it can kill is from the manual, and the
 * duration is a guess to be tuned. It lives on the asset.
 *
 * This also bought AbilityData a `Duration`, which is the general version of
 * the problem: anything charged once up front needs one, and anything that
 * costs per second does not.
 *
 * **Only while activated.** The implant itself is "a relatively painless
 * procedure ... as long as the tech is assigned", so carrying it costs
 * essence and no health. Activate hurts; WhileAssigned and Sustain do not.
 *
 * This used to invest 20 essence while surged. That was a placeholder put
 * there because Health was a hit counter and there was no way to take health
 * off anybody; no source mentions a surge costing essence, and techs "do not
 * require Essence as magic does". The 25 it **locks while assigned** is
 * untouched — that is the tech trade and it is real.
 *
 * **What is locked should vary by type, and does not yet.** A tech-stats
 * table Chris found puts Wired Reflexes at 2 essence blocked for a Troll,
 * 3 for a Dwarf and 4 for an Elf: the more magical the body, the more
 * cyberware costs it. Our pool is ten pips of ten, so that is 20/30/40 and
 * our flat 25 sits between the first two. This belongs on MetatypeData when
 * the types exist. Treat the numbers as reported rather than verified — that
 * table is an AI summary and its own footnote admits a price discrepancy.
 *
 * Still missing: faster reload, because Marker has no magazine to speed up,
 * and the katana deflect, because there is no katana and no directional
 * damage reduction. Both join the list when weapons get a model.
 *
 * Not on the HUD: AbilitySlotTile draws essence costs in pips and has no way
 * to say "and fifteen health". A tile showing this as free to use is now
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

    [Tooltip("Health taken the moment the surge starts: the muscle necrosis. The wiki puts it at 'somewhat less than a single pistol shot', and the marker does 20.")]
    [SerializeField]
    private float surgeHealthCost = 15f;

    /// Charge the health and go. Never refuses, and deliberately does not
    /// check whether you can survive it: "injuring and potentially even
    /// killing the user" is the design, so surging at 10 hp kills you.
    ///
    /// Paid here rather than in Sustain, on the wiki and IGN: "activating
    /// ... deals damage somewhat less than a single pistol shot would
    /// inflict", and "sacrifice some health for a short burst of speed".
    /// Both describe one payment for one burst. A drain per second would
    /// make it a tap you leave running, which is a different ability.
    ///
    /// Nothing has to react if this kills. CanAct() goes false next tick,
    /// which calls StopEverything: the surge ends, the lock is released and
    /// the scales reset. ApplyDamage's return is ignored for that reason.
    public override bool Activate(ref AbilityContext context)
    {
        if (surgeHealthCost <= 0f || context.Combatant == null)
            return true;

        Health health = context.Combatant.Health;
        if (health != null)
            health.ApplyDamage(surgeHealthCost, context.Combatant.gameObject);

        return true;
    }

    public override void WhileAssigned(ref AbilityContext context)
    {
        if (context.Movement == null)
            return;

        context.Movement.ScaleAbilitySpeed(passiveSpeedScale);
        context.Movement.ScaleAbilityJump(passiveJumpScale);
    }

    /// Stacks on top of WhileAssigned, which has already run this tick — so
    /// surged you are at 1.15 x 1.25 on your feet, not 1.25. Costs nothing:
    /// the whole price was paid on activation, and the duration on the asset
    /// is what stops it.
    public override void Sustain(ref AbilityContext context)
    {
        if (context.Movement == null)
            return;

        context.Movement.ScaleAbilitySpeed(surgeSpeedScale);
        context.Movement.ScaleAbilityJump(surgeJumpScale);
    }
}
