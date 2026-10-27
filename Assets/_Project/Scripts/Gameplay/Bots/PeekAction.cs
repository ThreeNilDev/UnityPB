using UnityEngine;

/*
 * Breaks cover enough to shoot. How that looks depends on the bunker:
 * prone cover rises a stance, low cover pops over the top, high cover
 * leans round an edge.
 *
 * The side is chosen from where the threat actually is, not from a timer.
 *
 * Staying out costs score, so the bot ducks back of its own accord and the
 * peek rhythm falls out of the scoring rather than being scheduled.
 */
public class PeekAction : BotAction
{
    private const float BlindRamp = 4f;      // seconds of blindness to full urge
    private const float BlindWeight = 0.8f;
    private const float ExposureCost = 0.7f;

    // How long a peek lasts and how fast it recovers are tunable per bot on
    // BotDecision (ExposureRamp, ExposureRecovery), live from the Bots tab.

    private float side = 1f;
    private float exposure;
    private bool active;
    private float exitedAt;

    public override string Name => "peek";

    public override float Score(BotDecision bot)
    {
        if (!bot.StateMachine.InCover)
            return 0f;

        if (!bot.AnyEnemyAlive())
            return 0f;

        float score = 0f;

        // I know roughly where someone is.
        if (bot.Vision.RemembersTarget)
            score += 0.7f;
        else if (bot.Hearing.HasRecentSound)
            score += 0.5f;

        // Blind for a while: break cover for information. This has to be able
        // to beat HoldAction's baseline or a bot that never sees anyone never looks.
        score += Mathf.Clamp01(bot.TimeSinceSeen / BlindRamp) * BlindWeight;

        // Hanging out in the open is how you get shot.
        score -= Mathf.Clamp01(CurrentExposure(bot) / bot.ExposureRamp) * ExposureCost;

        return score * bot.PeekWeight;
    }

    /// Exposure builds while peeking and wears off while tucked in. It used to
    /// reset only on Enter, but the stale penalty kept the score too low to
    /// ever Enter again, so after one long peek a bot never looked out again.
    private float CurrentExposure(BotDecision bot)
    {
        if (active)
            return exposure;

        return Mathf.Max(0f, exposure - (Time.time - exitedAt) * bot.ExposureRecovery);
    }

    public override void Enter(BotDecision bot)
    {
        side = ChooseSide(bot);
        exposure = CurrentExposure(bot);
        active = true;
    }

    public override void Tick(BotDecision bot)
    {
        exposure += Time.deltaTime;

        PlayerStateMachine sm = bot.StateMachine;

        CoverSegment cover = sm.CurrentCover;
        if (cover == null)
            return;

        // Prone cover peeks by rising a stance, not by leaning.
        if (cover.OccupyStance == Stance.Prone)
        {
            sm.SetMoveIntent(Vector2.zero);
            sm.SetStanceButton(false, true);
            return;
        }

        sm.SetStanceButton(false, false);

        // Low cover is popped over; high cover is edge-peeked.
        if (cover.CanRise)
        {
            sm.SetMoveIntent(new Vector2(0f, 1f));
            return;
        }

        Vector3 coverRight = Vector3.Cross(Vector3.up, sm.CurrentCoverFacing);
        Vector3 local = bot.transform.InverseTransformDirection(coverRight * side);
        sm.SetMoveIntent(new Vector2(local.x, local.z));
    }

    public override void Exit(BotDecision bot)
    {
        active = false;
        exitedAt = Time.time;

        bot.StateMachine.SetMoveIntent(Vector2.zero);
        bot.StateMachine.SetStanceButton(false, false);
    }

    /// Lean out whichever side the threat is on. No idea where they are?
    /// Try the other side from last time.
    private float ChooseSide(BotDecision bot)
    {
        PlayerStateMachine sm = bot.StateMachine;

        if (!sm.KnownThreat.HasValue)
            return -side;

        Vector3 coverRight = Vector3.Cross(Vector3.up, sm.CurrentCoverFacing);
        Vector3 toThreat = sm.KnownThreat.Value - bot.transform.position;

        return Vector3.Dot(toThreat, coverRight) >= 0f ? 1f : -1f;
    }
}