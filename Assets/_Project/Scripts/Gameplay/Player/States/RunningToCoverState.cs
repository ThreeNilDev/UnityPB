using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/*
 * Sprinting to a cover segment.
 *
 * The side of the bunker is chosen once, when the run starts, and carried
 * through to the cover state. Re-deciding it mid-run would make the
 * destination flip as the runner crosses the bunker's centre line.
 *
 * The route comes from the navmesh once, then this steers through its
 * corners using ordinary movement, so a bot and a player run the same way.
 *
 * A run from open ground can be cancelled by grabbing the stick. One
 * started from cover commits, because moving bunker to bunker is not
 * something you drift out of.
 */
public class RunningToCoverState : IPlayerState
{
    private const float StickThreshold = 0.3f;
    private const float CornerReachDistance = 0.4f;
    private const float StuckProgress = 0.25f; // metres that must be gained per check window
    private const float StuckTime = 0.5f;

    private readonly PlayerStateMachine owner;
    private readonly CoverSettings settings;
    private readonly NavMeshPath path = new NavMeshPath();
    private readonly List<Vector3> corners = new List<Vector3>();

    private CoverSegment target;
    private Vector3 chosenFacing;
    private Vector3 destination;
    private bool allowCancel;

    /// Where this run will end up standing. Lets bots avoid racing for the same spot.
    public Vector3 Destination => destination;

    private int cornerIndex;
    private float timeLeft;
    private float windowStartDistance;
    private float windowTimer;
    private float lastGain;
    private bool stickReleased;

    public RunningToCoverState(PlayerStateMachine owner, CoverSettings settings)
    {
        this.owner = owner;
        this.settings = settings;
    }

    public void SetTarget(CoverSegment segment, bool canCancel)
    {
        target = segment;
        allowCancel = canCancel;
        chosenFacing = segment.ChooseFacing(owner.TeamId, owner.transform.position, owner.KnownThreat);

        

        BuildPath();
        ResetProgress();
    }

    public void Enter()
    {
        owner.Movement.SetSpeedMultiplier(settings.SprintMultiplier);
        owner.Marker.SetTrigger(false);
        stickReleased = false;

        // Again now the cover state has exited: that is what sets the stance we run in.
        ResetTimeBudget();
    }

    public void Tick(float deltaTime)
    {
        if (target == null || !target.isActiveAndEnabled) { Cancel("target gone"); return; }
        if (CancelledByStick()) { Cancel("stick pushed"); return; }

        // Leaving the snake there's no headroom to crouch, so the cover state's
        // exit leaves us prone. Get up as soon as we're clear, or the whole run is a crawl.
        if (owner.StanceController.Current == Stance.Prone)
            owner.StanceController.SetStance(Stance.Crouched);

        timeLeft -= deltaTime;
        if (timeLeft <= 0f) { Cancel("timed out"); return; }

        Vector3 offset = OffsetToCorner();
        if (IsStuck(offset.magnitude, deltaTime))
        {
            Cancel($"stuck: gained {lastGain:F2}m in {StuckTime}s, corner {cornerIndex + 1}/{corners.Count}");
            return;
        }

        if (offset.sqrMagnitude <= ReachDistanceSqr())
        {
            if (OnLastCorner) Arrive();
            else NextCorner();
            return;
        }

        Steer(offset);
    }

    public void Exit()
    {
        owner.Movement.SetMoveInput(Vector2.zero);
        owner.Movement.SetSpeedMultiplier(1f);
        target = null;
        corners.Clear();
    }

    // ---- setting up ------------------------------------------------

    /// Asks the navmesh for a route, falling back to a straight line.
    private void BuildPath()
    {
        corners.Clear();

        destination = target.StandPosition(
            target.ClosestT(owner.transform.position), chosenFacing);

        // CalculatePath does not snap to the navmesh, so a stand position a
        // little off it fails outright. Snap the end the same way as the start.
        Vector3 goal = NavMesh.SamplePosition(destination, out NavMeshHit end, 1f, NavMesh.AllAreas)
            ? end.position
            : destination;

        if (NavMesh.CalculatePath(SampledStart(), goal, NavMesh.AllAreas, path)
            && path.status == NavMeshPathStatus.PathComplete)
        {
            for (int i = 1; i < path.corners.Length; i++) corners.Add(path.corners[i]);
        }

        if (corners.Count == 0)
        {
            // A straight line can run through the bunker we're leaving.
            corners.Add(destination);
            DebugHud.Set(owner.name, "path", $"none ({path.status}) — straight line");
        }
        else
        {
            DebugHud.Set(owner.name, "path", $"{corners.Count} corners");
        }

        ResetTimeBudget();
    }

    /// Half as long again as the run should take at the speed we're actually
    /// moving. Sprint speed alone assumed standing, so crouched runs were
    /// marginal and prone ones always timed out.
    private void ResetTimeBudget()
    {
        float speed = Mathf.Max(SprintSpeed() * owner.Movement.StanceMultiplier, 0.5f);
        timeLeft = PathLength() / speed * 1.5f + 1f;
    }

    /// Starts the path from where the body actually is, lean included, so
    /// two near-equal routes resolve to the side already committed to.
    private Vector3 SampledStart()
    {
        Vector3 lean = owner.transform.rotation * owner.Movement.ColliderOffset;
        Vector3 from = owner.transform.position + lean * 1.3f;

        return NavMesh.SamplePosition(from, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)
            ? hit.position
            : from;
    }

    private float PathLength()
    {
        float total = 0f;
        Vector3 previous = owner.transform.position;

        for (int i = 0; i < corners.Count; i++)
        {
            total += Vector3.Distance(previous, corners[i]);
            previous = corners[i];
        }

        return total;
    }

    private void ResetProgress()
    {
        cornerIndex = 0;
        ResetStuck();
    }

    // ---- running ---------------------------------------------------

    private bool OnLastCorner => cornerIndex == corners.Count - 1;

    private Vector3 OffsetToCorner()
    {
        Vector3 offset = corners[cornerIndex] - owner.transform.position;
        offset.y = 0f;
        return offset;
    }

    private float ReachDistanceSqr()
    {
        float reach = OnLastCorner ? settings.ArriveDistance : CornerReachDistance;
        return reach * reach;
    }

    private void NextCorner()
    {
        cornerIndex++;
        ResetStuck();
    }

    private void Steer(Vector3 offset)
    {
        Vector3 local = owner.transform.InverseTransformDirection(offset.normalized);
        owner.Movement.SetMoveInput(new Vector2(local.x, local.z));
    }

    private void Arrive()
    {
        float t = target.ClosestT(owner.transform.position);
        owner.transform.rotation = Quaternion.LookRotation(ArrivalFacing());
        owner.EnterCover(target, t, chosenFacing);
    }

    /// Lateral cover faces out across the bunker. Prone cover lies along
    /// its length, pointing whichever way the runner was already looking.
    private Vector3 ArrivalFacing()
    {
        if (target.OccupyStance != Stance.Prone) return chosenFacing;

        Vector3 along = target.EndPosition - target.StartPosition;
        along.y = 0f;
        along.Normalize();

        return Vector3.Dot(owner.transform.forward, along) >= 0f ? along : -along;
    }

    private float SprintSpeed() => owner.Movement.MoveSpeed * settings.SprintMultiplier;

    // ---- giving up -------------------------------------------------

    /// A fresh push cancels a run from open ground. The stick must be
    /// released first, so tapping a marker while already walking doesn't
    /// cancel the run it just started.
    private bool CancelledByStick()
    {
        if (!allowCancel) return false;

        bool pushed = owner.MoveIntent.sqrMagnitude > StickThreshold * StickThreshold;

        if (!pushed) { stickReleased = true; return false; }
        return stickReleased;
    }

    /// Distance not falling while we're still trying to move means
    /// something solid is in the way. Give up in half a second rather
    /// than jogging on the spot until the timeout.
    ///
    /// Progress is measured over a window of time, not per frame. A per-frame
    /// threshold depends on the frame rate: a crouched runner above ~90fps,
    /// or anyone crawling out of the snake, never cleared it and was always
    /// "stuck".
    private bool IsStuck(float distance, float deltaTime)
    {
        if (windowStartDistance < 0f)
        {
            windowStartDistance = distance;
            return false;
        }

        windowTimer += deltaTime;
        if (windowTimer < StuckTime)
            return false;

        lastGain = windowStartDistance - distance;
        windowStartDistance = distance;
        windowTimer = 0f;

        return lastGain < StuckProgress;
    }

    private void ResetStuck()
    {
        windowStartDistance = -1f;
        windowTimer = 0f;
    }

    private void Cancel(string reason)
    {
        DebugHud.Set(owner.name, "run", $"cancelled: {reason}");
        owner.ChangeState(owner.Free);
    }
}