using UnityEngine;

/*
 * What an ability is allowed to do to the body casting it.
 *
 * This interface exists because there are two bodies and there will not be a
 * third kind of ability. TestArena's player is a CharacterController driven by
 * PlayerMovement with a PlayerStance and a PlayerStateMachine; NetworkArena's
 * is a SimpleKCC driven by NetPlayer with none of those. PR 2 did not port
 * PlayerMovement, it replaced it, so every ability that reached into
 * PlayerMovement had nothing to reach into on the networked body.
 *
 * The answer is the one ProjectileSim already uses for shooting: one piece of
 * logic, an adapter either side. An ability is the logic, and it now asks the
 * body to do things rather than reaching for the components it expects to find
 * -- so if teleport ever behaves differently on the two bodies, the difference
 * is in one of the two adapters and not in the ability.
 *
 * Deliberately narrow. Everything here is either a question about the body's
 * current state or an instruction to change it, and nothing hands back a
 * component, because handing back a CharacterController is how we got here.
 *
 * Everything on it must be deterministic: no Time, no UnityEngine.Random,
 * nothing read off the frame. An implementation is called from
 * FixedUpdateNetwork, including on re-runs of past ticks.
 */
public interface IAbilityBody
{
    /// Where the body is. Its feet on the networked body, its centre in
    /// TestArena, which is why nothing here does arithmetic on it other than
    /// passing it to MoveTo and Fits.
    Vector3 Position { get; }

    /// Which way it is facing. Abilities use this for a direction basis
    /// rather than reading a transform, so a body whose aim lives in a KCC
    /// rather than in its transform answers the same question.
    Quaternion Rotation { get; }

    bool IsGrounded { get; }

    /// Crouched or lower. "Lower" matters: TestArena has prone and the
    /// networked body does not, and no ability should have to know which.
    bool IsCrouched { get; }

    /// False when the body is in no state to be given orders -- eliminated,
    /// or in a state that drives its own position, which is cover in
    /// TestArena and nothing yet over the wire. The loadout asks before it
    /// activates anything, so an ability never has to.
    bool CanAct { get; }

    /// Would the body fit here, standing as it stands now? The caller brings
    /// what counts as solid and how much to shrink the probe by, because
    /// those are tuning on the ability's asset; the shape is the body's own,
    /// because only the body knows it.
    bool Fits(Vector3 position, LayerMask blockers, float shrink);

    /// Put the body here, without it sliding on the way, and leave it
    /// travelling at `exitVelocity` in world space.
    ///
    /// The fall in progress is forgotten first, every time: arriving
    /// somewhere is not the end of a drop, and the speed built up getting
    /// there must not carry into it. The exit velocity is then written on
    /// top, so an ability says what the body is doing when it arrives rather
    /// than inheriting what it was doing before. Pass Vector3.zero to arrive
    /// stopped, which is what every caller did before this took a velocity.
    ///
    /// Deliberately not "keep the velocity you had". Chris, after playing:
    /// *"I dont think you are exiting at the same velocity as it feels like
    /// there are levels its trying to reach rather than a skill"*. Keeping
    /// the incoming velocity does not fix that -- blink upward while falling
    /// and you would arrive still falling. A velocity the ability chooses is
    /// what makes the cast a thing you aim.
    void MoveTo(Vector3 position, Vector3 exitVelocity);

    /// Back to neutral, before this tick's passives re-apply. Abilities get
    /// their own multiplier channel, separate from sprint and stance, so that
    /// all three can apply at once rather than the last writer winning.
    void ResetAbilityScales();

    void ScaleAbilitySpeed(float scale);

    void ScaleAbilityJump(float scale);

    /// Hurt the caster, as Wired Reflexes' surge does. No zone multiplier and
    /// no team check: the amount is final, and an ability that costs its
    /// caster health means that much health rather than that much times
    /// wherever its own hitbox happens to be.
    ///
    /// It may kill, and that is deliberate -- the surge is documented as
    /// "potentially even killing the user". The loadout needs no new code for
    /// it: CanAct goes false the next tick, which stops everything and
    /// releases the reserves.
    void TakeSelfDamage(float amount);
}
