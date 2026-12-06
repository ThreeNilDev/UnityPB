using UnityEngine;

/*
 * Eight metres in the direction you are moving, through anything in the way.
 * Casting while airborne sends you up instead, and while crouched sends you
 * down, which is what turns a dodge into a way through a ceiling or a floor.
 *
 * It is the first ability written, and it is a good first one precisely
 * because it moves the body: it proves the pool, the slot and the tick path
 * while being impossible to mistake for working when it is not.
 *
 * Deliberately not a raycast along the path. Passing through walls is the
 * whole point, so only the destination is tested, never the route.
 *
 * If the full distance is inside something, it tries progressively shorter
 * hops and takes the longest one that fits. The alternative — refusing
 * outright whenever eight metres lands in rock — makes it feel broken next to
 * any wall thicker than the step. Below MinimumDistance it refuses instead,
 * and the loadout hands the essence back, because a one-metre shuffle is not
 * what was paid for.
 *
 * Deterministic: the destination is a function of position, facing and this
 * tick's input, plus physics queries against geometry that every machine
 * shares. Nothing is read off the frame.
 */
[CreateAssetMenu(menuName = "Paintball/Abilities/Teleport")]
public class TeleportAbility : AbilityData
{
    [Header("Teleport")]
    [Tooltip("How far. Eight metres is two floors of the test building, which is the case worth getting right.")]
    [SerializeField]
    private float distance = 8f;

    [Tooltip("Shorter than this and it refuses rather than charging for a shuffle.")]
    [SerializeField]
    private float minimumDistance = 2f;

    [Tooltip("How much shorter each attempt gets when the destination is solid.")]
    [SerializeField]
    private float stepBack = 0.5f;

    [Tooltip("What counts as solid at the destination. The world, not bodies: landing in rock is the thing being avoided.")]
    [SerializeField]
    private LayerMask blockers = 1;

    [Tooltip("Shrinks the probe capsule so brushing a wall or standing on a floor does not read as blocked.")]
    [SerializeField]
    private float probeShrink = 0.9f;

    public override bool Activate(ref AbilityContext context)
    {
        Transform body = context.Body;
        CharacterController controller = context.Controller;

        if (body == null || controller == null)
            return false;

        Vector3 direction = Direction(ref context);

        // Off for the probe as well as the move: the controller is a collider
        // like any other, and a destination that overlaps where we started
        // would otherwise be blocked by the body doing the teleporting.
        bool wasEnabled = controller.enabled;
        controller.enabled = false;

        bool moved = false;
        for (float d = distance; d >= minimumDistance; d -= stepBack)
        {
            Vector3 candidate = body.position + direction * d;
            if (Occupied(candidate, body, controller))
                continue;

            body.position = candidate;
            moved = true;
            break;
        }

        if (wasEnabled)
            controller.enabled = true;

        if (!moved)
            return false;

        // The arrival is not the end of a fall, however far down it went, and
        // the speed built up on the way must not carry into it.
        // Not ?. on purpose: a UnityEngine.Object that has been destroyed is
        // not null to the null-conditional operator, only to Unity's own ==
        if (context.Movement != null)
            context.Movement.CancelFall();
        return true;
    }

    /// Up while airborne, down while crouched or prone, and otherwise the way
    /// you are travelling. Airborne wins over stance, so a crouch-jump still
    /// goes up — you cannot be falling and asking to go down through the floor
    /// you are falling toward.
    private Vector3 Direction(ref AbilityContext context)
    {
        PlayerMovement movement = context.Movement;
        if (movement != null && !movement.IsGrounded)
            return Vector3.up;

        PlayerStance stance = context.Stance;
        if (stance != null && stance.Current != Stance.Standing)
            return Vector3.down;

        return context.MoveDirection;
    }

    /// Would the body fit here? The capsule is the controller's own, shrunk a
    /// little, so the answer matches the shape that will have to live there.
    private bool Occupied(Vector3 position, Transform body, CharacterController controller)
    {
        float radius = controller.radius * probeShrink;
        Vector3 centre = position + body.rotation * controller.center;
        float half = Mathf.Max(0f, controller.height * 0.5f - radius);

        return Physics.CheckCapsule(
            centre - Vector3.up * half,
            centre + Vector3.up * half,
            radius,
            blockers,
            QueryTriggerInteraction.Ignore);
    }
}
