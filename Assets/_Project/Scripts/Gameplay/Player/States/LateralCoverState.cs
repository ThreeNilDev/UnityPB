using UnityEngine;

/*
 * Standing and crouched cover: the player is behind the bunker, facing
 * out across it.
 *
 *   Stick forward          rise one stance and shoot over the top
 *   Stick along the cover  slide; at an edge, after a pause, lean round it
 *   Stick away from cover  hold to leave
 *
 * The three are mutually exclusive and rise takes priority.
 *
 * Rising is read from the stick's own forward, not from the cover's axes,
 * because popping up is an action rather than a direction. Read in the
 * cover's frame it only behaves while square to the bunker: turn to aim at
 * someone off to one side and a forward push starts sliding instead.
 *
 * Leaving and sliding stay cover-relative, so they mean the same thing
 * whichever way the body is turned.
 *
 * Firing is only possible while leaning or risen, so full cover is blind.
 */
public class LateralCoverState : CoverStateBase
{
    private float endPauseTimer;

    private Vector3 coverForward;
    private Vector3 coverRight;
    private float alongPush;

    private bool wantsRise;
    private bool wantsLeave;
    private bool wantsSlide;

    public LateralCoverState(PlayerStateMachine owner, CoverSettings settings)
        : base(owner, settings) { }

    public override void Enter()
    {
        base.Enter();
        endPauseTimer = 0f;
    }

    protected override void TickCover(float deltaTime)
    {
        ReadIntent();

        if (HeldLongEnough(wantsLeave, deltaTime))
        {
            Leave();
            return;
        }

        bool atEdge = UpdateSlide(deltaTime);
        Vector3 lean = UpdateLean(atEdge, deltaTime);
        bool risen = UpdateStance();

        bool peeking = risen || lean.sqrMagnitude > 0f;
        if (wantsSlide && !atEdge && !settings.AllowSlideWhilePeeked)
            peeking = false;

        owner.Movement.MoveTo(StandPosition(), deltaTime);
        ApplyOffset(lean);
        owner.Marker.SetTrigger(peeking && owner.FireIntent);
    }

    /// Turns the stick into three mutually exclusive intents.
    private void ReadIntent()
    {
       coverForward = facing;
        coverRight = Vector3.Cross(Vector3.up, coverForward);

        Vector3 worldStick = WorldStick();
        float awayPush = -Vector3.Dot(worldStick, coverForward);
        alongPush = Vector3.Dot(worldStick, coverRight);

        float threshold = settings.PeekThreshold;

        wantsRise = owner.MoveIntent.y > threshold && cover.CanRise;
        wantsLeave = !wantsRise && awayPush > threshold && awayPush > Mathf.Abs(alongPush);
        wantsSlide = !wantsRise && !wantsLeave && Mathf.Abs(alongPush) > threshold;
    }

    /// Moves along the cover line. Returns true once an edge is reached,
    /// which point cover is always at.
    private bool UpdateSlide(float deltaTime)
    {
        if (!wantsSlide)
            return false;
        if (cover.IsPoint)
            return true;

        bool towardsEnd = AlongIncreases(Mathf.Sign(alongPush));
        bool atEdge = towardsEnd ? t >= 0.999f : t <= 0.001f;

        if (!atEdge)
        {
            Slide(settings.SlideSpeed, towardsEnd, deltaTime);
            endPauseTimer = 0f;
        }

        return atEdge;
    }

    /// At an edge, holding the push eases the player out around it after
    /// a pause, so reaching the end isn't the same as committing to it.
    private Vector3 UpdateLean(bool atEdge, float deltaTime)
    {
        if (!atEdge)
        {
            if (!wantsSlide)
                endPauseTimer = 0f;
            return Vector3.zero;
        }

        endPauseTimer += deltaTime;
        if (endPauseTimer < settings.EndPauseTime)
            return Vector3.zero;

        float push = Mathf.InverseLerp(settings.PeekThreshold, 1f, owner.MoveIntent.magnitude);
        float depth = Mathf.Lerp(settings.MinSideLean, settings.SideLean, push);

        return coverRight * Mathf.Sign(alongPush) * depth;
    }

    /// Rises if asked and there is headroom. Returns whether it worked.
    private bool UpdateStance()
    {
        if (!wantsRise)
        {
            owner.StanceController.SetStance(cover.OccupyStance);
            return false;
        }

        return owner.StanceController.SetStance(cover.RiseStance);
    }

    /// Start and End can be placed either way round, so work out whether
    /// pushing "right" along the cover increases t or decreases it.
    private bool AlongIncreases(float direction)
    {
        Vector3 startToEnd = cover.EndPosition - cover.StartPosition;
        bool rightPointsToEnd = Vector3.Dot(coverRight, startToEnd) > 0f;
        return direction > 0f ? rightPointsToEnd : !rightPointsToEnd;
    }
}
