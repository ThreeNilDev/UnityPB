using System.Collections.Generic;
using UnityEngine;

/*
 * What a bot can see. Decides nothing — it answers who the target is,
 * which part of them is exposed, and whether it can see them now.
 *
 * Checks run cheapest-first, and scans happen on a staggered interval
 * rather than every frame.
 */
public class BotVision : MonoBehaviour
{
    [SerializeField, Required]
    private Transform eye;

    [SerializeField]
    private float viewDistance = 40f;

    [SerializeField, Range(0f, 180f)]
    private float viewAngle = 110f;

    [SerializeField]
    private LayerMask sightBlockers;

    [SerializeField]
    private float scanInterval = 0.15f;

    [SerializeField]
    private float memoryTime = 2f;

    private Combatant self;
    private float nextScanTime;

    public Combatant Target { get; private set; }
    public Hitbox ExposedPart { get; private set; }
    public Vector3 LastKnownPosition { get; private set; }
    public float LastSeenTime { get; private set; } = -999f;

    public bool HasTarget => Target != null && !Target.IsEliminated;
    public bool CanSeeTarget => HasTarget && Time.time - LastSeenTime < scanInterval * 2f;
    public bool RemembersTarget => HasTarget && Time.time - LastSeenTime < memoryTime;

    private void Awake()
    {
        if (!TryGetComponent(out self))
        {
            Debug.LogError($"{name}: BotVision needs a Combatant on the same object.", this);
            enabled = false;
            return;
        }

        nextScanTime = Time.time + Random.Range(0f, scanInterval);
    }

    private void Update()
    {
        if (Time.time < nextScanTime)
            return;
        nextScanTime = Time.time + scanInterval;
        Scan();
    }

    private void Scan()
    {
        Vector3 eyePos = eye.position;
        Vector3 forward = transform.forward;
        float cosHalf = Mathf.Cos(viewAngle * 0.5f * Mathf.Deg2Rad);
        float sqrRange = viewDistance * viewDistance;

        Combatant best = null;
        Hitbox bestPart = null;
        float bestSqr = float.MaxValue;

        int enemies = 0;
        int tooFar = 0;
        int outsideView = 0;
        int blocked = 0;

        IReadOnlyList<Combatant> all = Combatant.All;
        for (int i = 0; i < all.Count; i++)
        {
            Combatant candidate = all[i];

            if (candidate == self || !candidate.InPlay) continue;
            if (!self.IsEnemyOf(candidate))
                continue;

            enemies++;

            float sqr = (candidate.transform.position - eyePos).sqrMagnitude;
            if (sqr > sqrRange) { tooFar++; continue; }
            if (sqr >= bestSqr)
                continue;

            Hitbox part = FirstVisiblePart(candidate, eyePos, forward, cosHalf, out bool anyInView);
            if (part == null)
            {
                if (anyInView) blocked++;
                else outsideView++;
                continue;
            }

            best = candidate;
            bestPart = part;
            bestSqr = sqr;
        }

        if (best != null)
        {
            Target = best;
            ExposedPart = bestPart;
            LastKnownPosition = bestPart.Center;
            LastSeenTime = Time.time;
        }
        else if (!RemembersTarget)
        {
            Target = null;
            ExposedPart = null;
        }

        // "nothing" alone can't tell range, view cone and cover apart; the tally can.
        DebugHud.Set(
            name,
            "vision",
            CanSeeTarget && ExposedPart != null ? $"sees {Target.name} ({ExposedPart.Zone})"
                : RemembersTarget ? "remembers"
                : $"nothing ({enemies} enemies: {tooFar} far, {outsideView} outside view, {blocked} blocked)"
        );
    }

    /// anyInView is true when at least one part was inside the view cone,
    /// so a null result can be told apart as "blocked" rather than "not looking".
    private Hitbox FirstVisiblePart(
        Combatant candidate,
        Vector3 eyePos,
        Vector3 forward,
        float cosHalf,
        out bool anyInView
    )
    {
        anyInView = false;
        IReadOnlyList<Hitbox> parts = candidate.Hitboxes;

        for (int i = 0; i < parts.Count; i++)
        {
            // Before anything dereferences the part: slots can be empty, and
            // the stance sets not in use are switched off.
            Hitbox part = parts[i];
            if (part == null || !part.isActiveAndEnabled)
                continue;

            Vector3 offset = part.Center - eyePos;
            float distance = offset.magnitude;
            if (distance < 0.01f)
                continue;

            if (Vector3.Dot(forward, offset / distance) < cosHalf)
                continue;

            anyInView = true;

            if (
                Physics.Linecast(eyePos, part.Center, sightBlockers, QueryTriggerInteraction.Ignore)
            )
                continue;

            return part;
        }

        return null;
    }

    private void OnDrawGizmosSelected()
    {
        if (eye == null)
            return;

        Gizmos.color = Color.yellow;
        float half = viewAngle * 0.5f;
        Gizmos.DrawRay(
            eye.position,
            Quaternion.Euler(0f, -half, 0f) * transform.forward * viewDistance
        );
        Gizmos.DrawRay(
            eye.position,
            Quaternion.Euler(0f, half, 0f) * transform.forward * viewDistance
        );

        if (!Application.isPlaying || Target == null)
            return;

        Gizmos.color = CanSeeTarget ? Color.red : Color.grey;
        Gizmos.DrawLine(eye.position, LastKnownPosition);
    }
}
