using UnityEngine;

/// Which strip of the field a bot plays, seen from its own end. Any means it
/// doesn't care, which is how bots behaved before lanes existed.
public enum Lane
{
    Any,
    Left,
    Centre,
    Right
}

public class FieldLayout : MonoBehaviour
{
    // Lanes are equal thirds of the field's width.
    private const float CentreHalf = 1f / 3f;
    private const float LaneWidth = 2f / 3f;

    [SerializeField, Required]
    private Transform redEnd;

    [SerializeField, Required]
    private Transform blueEnd;

    [Tooltip("Metres from the centre line to each side line. Select this object to see the lanes " +
             "drawn on the field, and adjust until the outer lines sit on the side lines.")]
    [SerializeField, Min(1f)]
    private float halfWidth = 15f;

    public static FieldLayout Current { get; private set; }

    private void Awake()
    {
        if (Current != null && Current != this)
            Debug.LogError($"{name}: a second FieldLayout is in the scene.", this);
        Current = this;
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    public Vector3 AttackDirection(TeamId team)
    {
        if (team == TeamId.None)
        {
            Debug.LogError($"{name}: AttackDirection called with TeamId.None.", this);
            return Vector3.forward;
        }

        Vector3 from = team == TeamId.Red ? redEnd.position : blueEnd.position;
        Vector3 to = team == TeamId.Red ? blueEnd.position : redEnd.position;

        Vector3 direction = to - from;
        direction.y = 0f;
        return direction.sqrMagnitude < 0.001f ? Vector3.forward : direction.normalized;
    }

    /// 0 at this team's own end, 1 at the enemy's.
    public float Advance(Vector3 position, TeamId team)
    {
        Vector3 from = team == TeamId.Red ? redEnd.position : blueEnd.position;
        Vector3 to = team == TeamId.Red ? blueEnd.position : redEnd.position;

        Vector3 axis = to - from;
        axis.y = 0f;

        float length = axis.magnitude;
        return length < 0.01f ? 0f : Vector3.Dot(position - from, axis / length) / length;
    }

    /// Across the field as this team sees it: -1 on its left side line, 0 on
    /// the centre line, +1 on its right. Red's left is blue's right.
    public float Side(Vector3 position, TeamId team)
    {
        Vector3 right = Vector3.Cross(Vector3.up, AttackDirection(team));
        return Vector3.Dot(position - redEnd.position, right) / halfWidth;
    }

    /// How many lanes out of its lane a position is: 0 inside it, 1 a whole
    /// lane over, 2 on the far side. Distance past the edge, not a yes/no, so
    /// a bunker just over the line costs less than one across the field.
    public float LaneMiss(Vector3 position, TeamId team, Lane lane)
    {
        if (lane == Lane.Any)
            return 0f;

        float side = Side(position, team);
        float gap;

        switch (lane)
        {
            case Lane.Left:
                gap = side - -CentreHalf;
                break;
            case Lane.Right:
                gap = CentreHalf - side;
                break;
            default:
                gap = Mathf.Abs(side) - CentreHalf;
                break;
        }

        return Mathf.Max(0f, gap) / LaneWidth;
    }

    /// Centre line, lane edges and side lines, from red's end to blue's.
    private void OnDrawGizmosSelected()
    {
        if (redEnd == null || blueEnd == null)
            return;

        Vector3 right = Vector3.Cross(Vector3.up, AttackDirection(TeamId.Red));

        Gizmos.color = Color.white;
        DrawLengthwise(right, 0f);
        DrawLengthwise(right, -1f);
        DrawLengthwise(right, 1f);

        Gizmos.color = Color.yellow;
        DrawLengthwise(right, -CentreHalf);
        DrawLengthwise(right, CentreHalf);
    }

    private void DrawLengthwise(Vector3 right, float side)
    {
        Vector3 offset = right * (side * halfWidth) + Vector3.up * 0.1f;
        Gizmos.DrawLine(redEnd.position + offset, blueEnd.position + offset);
    }
}
