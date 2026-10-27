using System.Collections.Generic;
using UnityEngine;

public enum BotRole
{
    Laner,
    SnakeRunner,
    BackAnchor
}

/*
 * A mark on the back line. Registers on enable, like CoverSegment: a
 * disabled spawn point is not a place to spawn.
 */
public class SpawnPoint : MonoBehaviour
{
    private static readonly List<SpawnPoint> all = new List<SpawnPoint>();
    public static IReadOnlyList<SpawnPoint> All => all;

    [SerializeField] private TeamId team;

    [Tooltip("Which job the bot starting here takes. Ignored for the human player.")]
    [SerializeField] private BotRole role = BotRole.Laner;

    [Tooltip("Which side of the field the bot starting here plays, seen from its own end. " +
             "Give teammates different lanes so they spread out. Ignored for the human player.")]
    [SerializeField] private Lane lane = Lane.Any;

    public TeamId Team => team;
    public BotRole Role => role;
    public Lane Lane => lane;

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void OnDrawGizmos()
    {
        Vector3 head = transform.position + Vector3.up;

        Gizmos.color = team == TeamId.Red ? Color.red : Color.cyan;
        Gizmos.DrawWireSphere(head, 0.4f);
        Gizmos.DrawLine(head, head + transform.forward * 2f);
    }
}