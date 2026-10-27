using UnityEngine;

/// Tucked in behind the bunker, showing nothing.
public class HoldAction : BotAction
{
    public override string Name => "hold";

    public override float Score(BotDecision bot)
    {
        // Holding is always a defensible choice.
        float score = 0.4f;

        // Shots nearby just now? Let it cool before showing yourself.
        if (bot.Hearing.HasRecentSound)
            score += 0.3f;

        return score * bot.HoldWeight;
    }

    public override void Tick(BotDecision bot)
    {
        bot.StateMachine.SetMoveIntent(Vector2.zero);
        bot.StateMachine.SetStanceButton(false, false);
    }
}