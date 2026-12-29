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
 * It asks the body whether it fits and tells the body to move, rather than
 * driving a CharacterController itself, which is what lets the same asset
 * work on the networked body: there the move is Simple KCC's SetPosition and
 * the probe measures the KCC's own capsule. See IAbilityBody.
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

    [Tooltip("How far below the destination there still has to be something to land on. 0 switches the check off. Generous on purpose: this is meant to refuse the void outside the map, not to refuse a long drop.")]
    [SerializeField]
    private float maxDrop = 16f;

    public override bool Activate(ref AbilityContext context)
    {
        IAbilityBody body = context.Body;
        if (body == null)
            return false;

        Vector3 direction = Direction(ref context);

        for (float d = distance; d >= minimumDistance; d -= stepBack)
        {
            Vector3 candidate = body.Position + direction * d;
            if (!body.Fits(candidate, blockers, probeShrink))
                continue;

            if (!HasFloorUnder(candidate))
                continue;

            // MoveTo forgets the fall as well as moving, so a teleport is
            // also a way to survive a drop.
            body.MoveTo(candidate);
            return true;
        }

        return false;
    }

    /// Is there anything at all to land on below here?
    ///
    /// Chris, after playing: "you can fall of the screen quite easy with it".
    /// Passing through walls is the whole point of this ability, and the
    /// arena is a walled box standing in nothing -- so eight metres through
    /// the perimeter wall put you outside the world with no floor under you,
    /// falling until something fetched you back. That is not a teleport with
    /// a drawback, it is a teleport that kills you for using it in the
    /// direction you happened to be running.
    ///
    /// So the destination now has to have *something* under it. The shorter
    /// hops are tried in turn, which means teleporting at a perimeter wall
    /// stops you short of it rather than refusing outright, and the refusal
    /// only happens when every distance down to the minimum is over the void.
    ///
    /// Deliberately not a "can you survive the fall" check. maxDrop is far
    /// taller than anything in either scene, so a legitimate drop from the
    /// top of the test building still passes and still hurts. The one thing
    /// being refused is the bottomless kind.
    ///
    /// Deterministic: a raycast against the same static geometry on every
    /// machine. No Time, no Random.
    private bool HasFloorUnder(Vector3 position)
    {
        if (maxDrop <= 0f)
            return true;

        // Started a little above the destination rather than at it. The
        // body's origin is its feet on the networked body, and a ray that
        // starts exactly on a surface can miss it.
        Vector3 from = position + Vector3.up * 0.5f;

        return Physics.Raycast(
            from, Vector3.down, maxDrop + 0.5f, blockers, QueryTriggerInteraction.Ignore);
    }

    /// Up while airborne, down while crouched or prone, and otherwise the way
    /// you are travelling. Airborne wins over stance, so a crouch-jump still
    /// goes up — you cannot be falling and asking to go down through the floor
    /// you are falling toward.
    private Vector3 Direction(ref AbilityContext context)
    {
        if (!context.Body.IsGrounded)
            return Vector3.up;

        if (context.Body.IsCrouched)
            return Vector3.down;

        return context.MoveDirection;
    }
}
