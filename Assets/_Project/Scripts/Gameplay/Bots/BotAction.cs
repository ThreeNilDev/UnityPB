using UnityEngine;

/// <summary>
/// One thing a bot can choose to do. Score it, and if it wins, run it.
/// Enter/Tick/Exit mirror IPlayerState deliberately.
/// </summary>
public abstract class BotAction
{
    public abstract string Name { get; }

    /// <summary>Higher wins. Keep the raw result roughly 0..1 before role weighting.</summary>
    public abstract float Score(BotDecision bot);

    public virtual void Enter(BotDecision bot) { }
    public virtual void Tick(BotDecision bot) { }
    public virtual void Exit(BotDecision bot) { }
}