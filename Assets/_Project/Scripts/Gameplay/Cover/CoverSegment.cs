using System.Collections.Generic;
using UnityEngine;

public enum CoverFacingMode { PerTeam, Fixed }

/*
 * A line of standing positions beside a bunker.
 *
 * The line itself runs through the bunker's centre; `standoff` pushes the
 * occupant back from it, and which way they're pushed is the facing. So a
 * single segment serves both teams, from either side.
 *
 * `Fixed` is for cover you occupy rather than hide behind — the snake,
 * which both teams lie in facing the same way down its length.
 */
public class CoverSegment : MonoBehaviour
{
    [SerializeField] private Stance occupyStance = Stance.Crouched;
    [SerializeField, Required] private Transform start;
    [SerializeField, Required] private Transform end;
    [SerializeField] private CoverFacingMode facingMode = CoverFacingMode.PerTeam;
    [SerializeField] private float standoff = 0.9f;
    [SerializeField] private float sideDeadzone = 0.25f;

    private static readonly List<CoverSegment> all = new List<CoverSegment>();
    public static IReadOnlyList<CoverSegment> All => all;

    public Stance OccupyStance => occupyStance;
    public Stance RiseStance => occupyStance.RiseOne();
    public bool CanRise => RiseStance != occupyStance;

    public Vector3 StartPosition => start != null ? start.position : transform.position;
    public Vector3 EndPosition => end != null ? end.position : transform.position;

    public float Length => Vector3.Distance(StartPosition, EndPosition);
    public bool IsPoint => Length < 0.05f;

    /// The bunker's axis, flattened. Which end of it is "out" depends on
    /// who is using the cover, which is what ChooseFacing decides.
    private Vector3 Axis
    {
        get
        {
            Vector3 axis = transform.forward;
            axis.y = 0f;
            return axis.sqrMagnitude < 0.001f ? Vector3.forward : axis.normalized;
        }
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private void Start()
    {
        if (facingMode == CoverFacingMode.PerTeam && FieldLayout.Current == null)
            Debug.LogError($"{name}: PerTeam facing needs a FieldLayout in the scene.", this);
    }

    public Vector3 PositionAt(float t) =>
        Vector3.Lerp(StartPosition, EndPosition, Mathf.Clamp01(t));

    public float ClosestT(Vector3 worldPosition)
    {
        Vector3 a = StartPosition;
        Vector3 ab = EndPosition - a;

        float sqrLength = ab.sqrMagnitude;
        if (sqrLength < 0.0001f) return 0f;

        return Mathf.Clamp01(Vector3.Dot(worldPosition - a, ab) / sqrLength);
    }

    /// Where the occupant stands, once a side has been chosen.
    public Vector3 StandPosition(float t, Vector3 facing) => PositionAt(t) - facing * standoff;

    /// Which way the occupant will face. Decided once, when cover is taken,
    /// in order of what we know: a visible enemy, then the side approached
    /// from, then which way this team is attacking.
    public Vector3 ChooseFacing(TeamId team, Vector3 fromPosition, Vector3? threatPosition = null)
    {
        if (facingMode == CoverFacingMode.Fixed) return Axis;

        Vector3 centre = PositionAt(ClosestT(fromPosition));

        // Stand on the far side from a known enemy.
        if (threatPosition.HasValue)
        {
            Vector3 toThreat = threatPosition.Value - centre;
            toThreat.y = 0f;

            if (toThreat.sqrMagnitude > 0.01f)
            {
                float d = Vector3.Dot(toThreat.normalized, Axis);
                if (Mathf.Abs(d) > sideDeadzone) return d >= 0f ? Axis : -Axis;
            }
        }

        // Otherwise stay on the side we walked in from.
        Vector3 toOccupant = fromPosition - centre;
        toOccupant.y = 0f;

        if (toOccupant.sqrMagnitude > 0.01f)
        {
            float d = Vector3.Dot(toOccupant.normalized, Axis);
            if (Mathf.Abs(d) > sideDeadzone) return d >= 0f ? -Axis : Axis;
        }

        return TeamFacing(team);
    }

    /// Fallback only: the side that is behind this bunker relative to the
    /// direction this team attacks. Used when nothing better is known.
    private Vector3 TeamFacing(TeamId team)
    {
        if (FieldLayout.Current == null) return Axis;

        Vector3 attack = FieldLayout.Current.AttackDirection(team);
        return Vector3.Dot(attack, Axis) >= 0f ? Axis : -Axis;
    }

    private void OnDrawGizmos()
    {
        Vector3 a = StartPosition;
        Vector3 b = EndPosition;
        Vector3 axis = Axis;

        Color colour = occupyStance switch
        {
            Stance.Standing => Color.cyan,
            Stance.Prone => Color.yellow,
            _ => Color.green
        };

        float height = occupyStance switch
        {
            Stance.Standing => 1.0f,
            Stance.Prone => 0.3f,
            _ => 0.6f
        };

        // The centre line, faint — nobody stands here.
        Gizmos.color = new Color(colour.r, colour.g, colour.b, 0.3f);
        Gizmos.DrawLine(a, b);

        Gizmos.color = colour;
        DrawSide(a, b, -axis * standoff, height);

        if (facingMode == CoverFacingMode.PerTeam)
            DrawSide(a, b, axis * standoff, height);
    }

    private void DrawSide(Vector3 a, Vector3 b, Vector3 offset, float height)
    {
        Vector3 sa = a + offset;
        Vector3 sb = b + offset;

        Gizmos.DrawLine(sa, sb);
        Gizmos.DrawWireSphere(sa + Vector3.up * height, 0.5f);
        Gizmos.DrawWireSphere(sb + Vector3.up * height, 0.5f);

        Gizmos.DrawRay((sa + sb) * 0.5f + Vector3.up * height, -offset.normalized * 1.5f);
    }
}