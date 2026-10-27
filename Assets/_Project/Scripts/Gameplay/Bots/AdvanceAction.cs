using UnityEngine;

/*
 * Moves to better cover further up the field.
 *
 * Pushing past the centre without a numbers advantage is penalised rather
 * than forbidden. A veto deadlocked every even game: in a 2v2 nobody ever has
 * the numbers, so everyone stopped just short of halfway for good. Prefer
 * multipliers to early returns unless the action is genuinely impossible.
 *
 * A run that gets cancelled puts this action on a cooldown and blacklists the
 * segment it failed to reach until a run somewhere else succeeds, so a bad
 * path can't lock the bot into retrying it forever.
 */
public class AdvanceAction : BotAction
{
    private const float Centre = 0.5f;
    private const float Committed = 1.5f;   // beats everything while a run is in progress
    private const float Exposed = 1.2f;     // standing in the open is always worth fixing
    private const float RetryDelay = 4f;
    private const float Grace = 0.5f;       // let the state machine actually start the run
    private const float OutnumberedPenalty = 0.35f;

    private CoverSegment target;
    private CoverSegment failed;
    private float startedAt;
    private float nextAttempt;

    public override string Name => "adv";

    public override float Score(BotDecision bot)
    {
        PlayerStateMachine sm = bot.StateMachine;

        // Already running somewhere. Don't change your mind halfway.
        if (sm.MovingToCover)
            return Committed;

        if (Time.time < nextAttempt)
            return 0f;

        if (!bot.AnyEnemyAlive())
            return 0f;

        float floor = sm.InCover ? bot.Cover.AdvanceOf(sm.CurrentCover) + 0.02f : -1f;

        target = bot.Cover.FindCover(sm.CurrentCover, failed, floor);
        if (target == null)
            return 0f;

        if (!sm.InCover)
            return Exposed;

        float gain = bot.Cover.AdvanceOf(target) - bot.Cover.AdvanceOf(sm.CurrentCover);
        float score = gain * bot.PushWeight;

        // Pushing past halfway without the numbers is how you get traded out.
        // A penalty rather than a veto, so an even game still develops.
        if (bot.Cover.AdvanceOf(target) > Centre && !bot.HasNumbersAdvantage())
            score *= OutnumberedPenalty;

        return score;
    }

    public override void Enter(BotDecision bot) => StartRun(bot);

    private void StartRun(BotDecision bot)
    {
        startedAt = Time.time;

        if (target != null)
            bot.StateMachine.RequestCover(target);
    }

    public override void Tick(BotDecision bot)
    {
        PlayerStateMachine sm = bot.StateMachine;

        // Neither running nor arrived, after a grace period: the run was
        // cancelled. Blacklist that segment and wait before trying again.
        if (Time.time - startedAt > Grace && !sm.MovingToCover && !sm.InCover)
        {
            failed = target;
            nextAttempt = Time.time + RetryDelay;
            DebugHud.Set(bot.name, "adv", $"run failed → {RetryDelay:F0}s cooldown");
            return;
        }

        if (Time.time - startedAt > Grace && sm.InCover && !sm.MovingToCover)
        {
            // Arrived. Whatever went wrong with the old segment, try it again in future.
            failed = null;

            // Still the winning action, so there's somewhere further up worth
            // going. BotDecision only calls Enter when the action changes, so
            // without this a bot that arrived somewhere kept "advancing" in place.
            // The target check waits for Score to pick past the bunker we're in.
            if (target != null && target != sm.CurrentCover && Time.time >= nextAttempt)
                StartRun(bot);
        }

        // RunningToCoverState does the steering. Hold the stick still so it
        // doesn't read input as a cancel.
        sm.SetMoveIntent(Vector2.zero);
        sm.SetStanceButton(false, false);
    }
}