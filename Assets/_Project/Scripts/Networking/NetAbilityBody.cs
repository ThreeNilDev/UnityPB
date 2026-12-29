#if UNITYPB_FUSION
using Fusion.Addons.SimpleKCC;
using UnityEngine;

/*
 * NetworkArena's half of the ability seam: an IAbilityBody over the Simple KCC
 * player. The twin of PlayerAbilityBody, and they are worth reading side by
 * side -- if an ability ever behaves differently on the two bodies, the
 * difference is in one of these two files.
 *
 * Everything it needs is on the same object, so there is nothing to wire: the
 * KCC, NetPlayer and Health are all on the root of the spawned prefab. That
 * is deliberate rather than lucky. These bodies come out of
 * NetworkRunner.Spawn at runtime, so a prefab reference to anything outside
 * itself would be null, which is the same reason NetMarker finds the splat
 * pool for itself.
 *
 * What it does not have, because NetPlayer does not: stances, cover, or a
 * state machine. IsCrouched is the crouch *button*, not a stance, and CanAct
 * only asks whether the body is out. Both answers come back narrower here
 * than in TestArena and no ability has to know that.
 *
 * Only the state authority ever calls the mutating half of this. See
 * NetAbilityLoadout for why.
 */
[RequireComponent(typeof(SimpleKCC))]
public class NetAbilityBody : MonoBehaviour, IAbilityBody, ICharacterBody
{
    private SimpleKCC kcc;
    private NetPlayer player;
    private Health health;

    private void Awake()
    {
        kcc = GetComponent<SimpleKCC>();
        player = GetComponent<NetPlayer>();
        health = GetComponent<Health>();
    }

    /// The KCC's position is the body's feet, where TestArena's is its
    /// centre. Nothing here or in any ability does arithmetic on it beyond
    /// handing it back to MoveTo and Fits, which is what lets the two differ.
    public Vector3 Position => kcc != null ? kcc.Position : transform.position;

    /// Yaw only, which is the same basis NetPlayer turns movement input with.
    /// Pitch deliberately left out: a teleport in the direction you are
    /// moving should not dive into the floor because you were looking down.
    public Quaternion Rotation => kcc != null ? kcc.TransformRotation : transform.rotation;

    public bool IsGrounded => kcc != null && kcc.IsGrounded;

    /// The crouch button, not a stance, because this body has no stances.
    /// Read from the tick's input by NetPlayer rather than from a component,
    /// so it is the same answer on a re-run of the same tick.
    public bool IsCrouched => player != null && player.IsCrouching;

    /// Nothing drives this body's position but the KCC, so unlike TestArena
    /// there is no cover state to refuse for. Being out is the only reason.
    public bool CanAct => health == null || !health.IsEliminated;

    // ---- ICharacterBody. Questions the animation layer asks. Unlike
    // everything above, these are read once a frame in Render and never from
    // FixedUpdateNetwork, so they may safely be interpolated, smoothed, or
    // approximate -- see ICharacterBody for why that matters.

    /// RealVelocity is where the body actually went last tick rather than what
    /// it was asked to do, so a run into a wall reads as a stop and the legs
    /// stop with it.
    public Vector3 Velocity => kcc != null ? kcc.RealVelocity : Vector3.zero;

    /// Nearest of the three to a body that has no stances: the crouch button
    /// is either down or it is not, and prone does not exist over the wire.
    public Stance Stance =>
        player != null && player.IsCrouching ? Stance.Crouched : Stance.Standing;

    /// x is the pitch; the yaw is asked for and thrown away because
    /// GetLookRotation has no pitch-only overload.
    public float LookPitch => kcc != null ? kcc.GetLookRotation(true, false).x : 0f;

    public float VerticalVelocity => kcc != null ? kcc.RealVelocity.y : 0f;

    /// Always zero: there is no cover over the wire to lean out of.
    public Vector3 LeanOffset => Vector3.zero;

    /// The probe capsule is the KCC's own, shrunk a little, so the answer
    /// matches the shape that will have to live there.
    ///
    /// The collider goes off for the query for the same reason the
    /// CharacterController does in PlayerAbilityBody: it is a collider like
    /// any other, and a destination overlapping where we started would
    /// otherwise be blocked by the body doing the moving. Nothing steps
    /// between the two assignments -- CheckCapsule is synchronous -- so the
    /// KCC never sees it missing.
    public bool Fits(Vector3 position, LayerMask blockers, float shrink)
    {
        CapsuleCollider capsule = kcc != null ? kcc.Collider : null;
        if (capsule == null)
            return false;

        // Shrinking the radius alone never made the probe any shorter: the
        // end spheres simply moved apart to fill the same height, so the
        // bottom of it stayed exactly on the floor the body was standing on
        // and a destination on perfectly good ground could read as blocked.
        // The slack the shrink frees up now lifts the bottom clear. Only the
        // bottom -- lowering the top as well would let the probe fit under a
        // ceiling the body does not, and arriving inside one is worse than
        // being refused.
        float radius = capsule.radius * shrink;
        float inset = Mathf.Max(0f, capsule.radius - radius);
        Vector3 centre = position + Rotation * capsule.center;
        float top = Mathf.Max(0f, capsule.height * 0.5f - radius);
        float bottom = Mathf.Max(0f, top - inset);

        bool wasEnabled = capsule.enabled;
        capsule.enabled = false;

        bool blocked = Physics.CheckCapsule(
            centre - Vector3.up * bottom,
            centre + Vector3.up * top,
            radius,
            blockers,
            QueryTriggerInteraction.Ignore);

        capsule.enabled = wasEnabled;

        return !blocked;
    }

    /// SetPosition is the KCC's own way of being moved without sliding there,
    /// and ResetVelocity is what CancelFall is on the other body: the arrival
    /// is not the end of a drop and the speed built up getting there must not
    /// carry into it.
    ///
    /// The aim is deliberately left alone. NetPlayer.Teleport also sets the
    /// look rotation, which is right for a spawn and wrong for an ability --
    /// being spun round to face north is not what a teleport was asked for.
    public void MoveTo(Vector3 position, Vector3 exitVelocity)
    {
        if (kcc == null)
            return;

        kcc.SetPosition(position);
        kcc.ResetVelocity();

        // The KCC's own velocity and NetPlayer's are two different things since
        // protocol 10: the KCC is told a velocity every tick, and NetPlayer is
        // what accumulates it. Resetting only the KCC's would leave the body
        // accelerating out of the arrival from whatever it had before the
        // blink, so a teleport at a run would still be running on landing.
        if (player == null)
            return;

        player.ResetPlanarVelocity();

        // ...and then whatever the ability wants it doing on arrival. Launch
        // splits the vector: the horizontal into the [Networked] velocity, the
        // vertical into an impulse that this same tick's kcc.Move spends. Zero
        // leaves the two resets above standing, so this costs nothing when no
        // velocity was asked for.
        player.Launch(exitVelocity);
    }

    public void ResetAbilityScales()
    {
        if (player != null)
            player.ResetAbilityScales();
    }

    public void ScaleAbilitySpeed(float scale)
    {
        if (player != null)
            player.ScaleAbilitySpeed(scale);
    }

    public void ScaleAbilityJump(float scale)
    {
        if (player != null)
            player.ScaleAbilityJump(scale);
    }

    /// Host only, like every other damage in this scene. Health does the
    /// arithmetic it has always done and NetHealth publishes the result, so
    /// the surge costing you 15 shows up on every machine without this
    /// knowing a wire exists.
    public void TakeSelfDamage(float amount)
    {
        if (amount <= 0f || health == null)
            return;

        health.ApplyDamage(amount, gameObject);
    }
}
#endif
