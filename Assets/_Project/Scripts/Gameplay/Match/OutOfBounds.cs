using System.Collections.Generic;
using UnityEngine;

/*
 * Catches anyone who has left the world and puts them back.
 *
 * A height and not a volume, on purpose. Nothing outside the arena has any
 * ground under it, so leaving it at all — over a wall, through one, or off the
 * top of the building — turns into falling within a second, and one line well
 * below the lowest real floor catches every case. A box to stay inside would
 * need its own set of numbers kept in step with the scene by hand, and would
 * not catch anything this misses.
 *
 * Falling out counts as an elimination, not a free reset. A round you can
 * escape from by jumping off the map, with a losing fight behind you, is not a
 * round. RoundManager already knows the difference between the two cases: in
 * free roam an elimination respawns you, in a real round it is a death. So
 * nothing new is needed here for either, and the behaviour stays in step with
 * ordinary deaths for free.
 *
 * The body is moved back first and eliminated second, so the fall stops even
 * if nothing is listening to the event.
 *
 * Until now the arena was walled high enough that jumping could not get out of
 * it, which was geometry holding the gap shut. The first ability that moves a
 * player vertically reopens it, which is why this exists before Teleport
 * rather than after.
 */
public class OutOfBounds : MonoBehaviour
{
    [Tooltip("A body below this height has left the world. Well under the lowest floor in the scene.")]
    [SerializeField]
    private float floorY = -10f;

    [SerializeField, Required]
    private Spawner spawner;

    /// How many times anybody has been fetched back this session. On the HUD,
    /// because falling out is easy to miss when it happens to a bot, and a
    /// count that will not stop climbing is the first sign a scene has a hole
    /// in it.
    public int Recoveries { get; private set; }

    private void Update()
    {
        IReadOnlyList<Combatant> bodies = Combatant.All;
        for (int i = 0; i < bodies.Count; i++)
        {
            Combatant body = bodies[i];
            if (body == null || body.transform.position.y > floorY)
                continue;

            Recover(body);
        }
    }

    private void Recover(Combatant body)
    {
        float leftAt = body.transform.position.y;

        // Checked before the move, because being out already means this was a
        // body lying where it died sliding off an edge, not a death.
        bool alreadyOut = body.IsEliminated;

        if (!(spawner != null && spawner.PlaceOne(body)))
        {
            // The fallback must not fail. A body left below the floor is
            // recovered again next frame, and the frame after that, for ever.
            body.transform.position = transform.position + Vector3.up;
            Debug.LogWarning(
                $"{body.name} left the world and has no spawn point to go back to, so it was put on " +
                $"{name} instead. Check the spawn points for {body.TeamId}.", this);
        }

        // The speed built up on the way down must not carry into the arrival.
        if (body.TryGetComponent(out PlayerMovement movement))
            movement.CancelFall();

        Recoveries++;
        DebugHud.Set("bounds", $"out of bounds: {Recoveries}");

        if (alreadyOut)
            return;

        Debug.Log($"{body.name} left the world at y {leftAt:F0} and was brought back.");
        body.Health.Eliminate(null);
    }
}
