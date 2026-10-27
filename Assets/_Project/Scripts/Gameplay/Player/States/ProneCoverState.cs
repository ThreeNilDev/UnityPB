using UnityEngine;

/*
 * Prone cover, such as the snake: the player lies inside the bunker,
 * aligned with its length rather than facing across it.
 *
 *   Stick along the line   crawl, slowly
 *   Stick held at an end   after a pause, edge out past the lip; keep
 *                          holding and crawl out of cover entirely
 *   Stance button held     rise one stance to shoot
 *
 * There is no sideways lean — the cover has no meaningful sides — and
 * leaving happens at the ends only, which is how a snake is played.
 *
 * Look is clamped relative to the direction entered, so the body and the
 * view can't end up facing opposite ways down a bunker you're lying in.
 */
public class ProneCoverState : CoverStateBase
{
    private float edgePauseTimer;
    private bool hasTravelled;

    private Vector3 along;
    private float pushAlong;
    private bool pushing;
    private bool atEdge;
    private bool pastPause;

    public ProneCoverState(PlayerStateMachine owner, CoverSettings settings)
        : base(owner, settings) { }

    public override void Enter()
    {
        base.Enter();
        edgePauseTimer = 0f;
        hasTravelled = false;
        owner.Look.SetYawClamp(owner.transform.forward, settings.ProneYawRange);
    }

    public override void Exit()
    {
        owner.Look.ClearYawClamp();
        base.Exit();
    }

    protected override void TickCover(float deltaTime)
    {
        ReadIntent();
        UpdateCrawl(deltaTime);

        Vector3 lean = UpdateEdge(deltaTime);
        if (HeldLongEnough(pastPause, deltaTime)) { Leave(); return; }

        bool risen = UpdateStance();

        bool peeking = risen || lean.sqrMagnitude > 0f;
        if (pushing && !atEdge && peeking && !settings.AllowSlideWhilePeeked) peeking = false;

        owner.Movement.MoveTo(StandPosition(), deltaTime);
        ApplyOffset(lean);
        owner.Marker.SetTrigger(peeking && owner.FireIntent);
    }

    /// The stick, measured along the bunker's length.
    private void ReadIntent()
    {
        along = cover.EndPosition - cover.StartPosition;
        along.y = 0f;
        along.Normalize();

        pushAlong = Vector3.Dot(WorldStick(), along);
        pushing = Mathf.Abs(pushAlong) > settings.PeekThreshold;

        atEdge = pushing && (pushAlong > 0f ? t >= 0.999f : t <= 0.001f);
    }

    private void UpdateCrawl(float deltaTime)
    {
        if (!pushing || atEdge || cover.IsPoint) return;

        Slide(settings.ProneSlideSpeed, pushAlong > 0f, deltaTime);
        hasTravelled = true;
        edgePauseTimer = 0f;
    }

    /// At an end, holding the push eases the player out past the lip.
    /// hasTravelled is what stops entering near an end being an instant
    /// way back out of it.
    private Vector3 UpdateEdge(float deltaTime)
    {
        pastPause = false;

        if (!atEdge || !hasTravelled)
        {
            edgePauseTimer = 0f;
            return Vector3.zero;
        }

        edgePauseTimer += deltaTime;
        if (edgePauseTimer < settings.EndPauseTime) return Vector3.zero;

        pastPause = true;

        float push = Mathf.InverseLerp(settings.PeekThreshold, 1f, owner.MoveIntent.magnitude);
        float depth = Mathf.Lerp(settings.MinSideLean, settings.SideLean, push);

        return along * Mathf.Sign(pushAlong) * depth;
    }

    /// Rises if asked and there is headroom. Returns whether it worked.
    private bool UpdateStance()
    {
        if (owner.StanceButtonHeld && cover.CanRise
            && owner.StanceController.SetStance(cover.RiseStance)) return true;

        owner.StanceController.SetStance(cover.OccupyStance);
        return false;
    }
}