using UnityEngine;

/*
 * What the animation layer needs to know about the body it is drawing.
 *
 * The same reason IAbilityBody exists, for the same two bodies. TestArena's
 * player is a CharacterController with PlayerMovement, PlayerStance,
 * PlayerLook and a Combatant; NetworkArena's is a SimpleKCC driven by
 * NetPlayer with none of those. CharacterAnimator used to hold a serialised
 * reference to all four of the first set, which is why a networked body could
 * not be animated at all: there was nothing for those fields to point at.
 *
 * So, as with abilities: one piece of logic, an adapter either side. The two
 * adapters are the ones that already exist -- PlayerAbilityBody and
 * NetAbilityBody -- because a body that can be asked "where are you, are you
 * grounded, are you crouched" for an ability is the same body the animator
 * has to ask "how fast are you going, which way are you looking". A third
 * component per body would have been two more things for a builder to wire
 * and to forget.
 *
 * Everything here is a question, never an instruction. The animator is
 * presentation and must not be able to change the thing it is drawing: see
 * docs/characters-and-animation.md, which is explicit that animation reads
 * state and nothing reads back from it. That is also what lets it move to
 * Render() over the wire without the simulation noticing.
 *
 * Unlike IAbilityBody, nothing here has to be deterministic. It is read once
 * a frame to set Animator parameters, never from FixedUpdateNetwork, so a
 * value that differs between two machines costs a slightly different pose and
 * nothing else.
 */
public interface ICharacterBody
{
    /// World-space velocity. The animator turns it into the body's own axes
    /// itself, because it is the thing that knows which way the model faces.
    Vector3 Velocity { get; }

    /// Standing, crouched or prone. The networked body has no stances and
    /// answers with the nearest of the three, so no caller has to know which
    /// kind of body it is holding.
    Stance Stance { get; }

    /// Pitch in degrees, for the aim offset. Positive is down, as PlayerLook
    /// and the KCC both report it.
    float LookPitch { get; }

    bool IsGrounded { get; }

    /// Metres per second up. Used to tell a jump from a fall, and to call a
    /// take-off airborne on its first frame rather than waiting out the
    /// grounded flicker.
    float VerticalVelocity { get; }

    /// How far the collider has been pushed off the body's pivot, in the
    /// body's own local space. TestArena's cover lean slides the capsule
    /// sideways without turning the body, and the drawn model has to go with
    /// it or it stands where the bullets no longer are. Zero on a body that
    /// has no cover, which is every networked one.
    Vector3 LeanOffset { get; }
}
