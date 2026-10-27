using System.Collections.Generic;
using UnityEngine;

/*
 * Live tuning for bot behaviour. Pick a bot, drag its values while a round
 * plays out, and watch the decision line change underneath.
 */
public class BotsPanel : DebugPanel
{
    private BotDecision selected;
    private int builtCount = -1;

    public override string Title => "Bots";

    public override bool NeedsRebuild => BotDecision.All.Count != builtCount;

    public override void Open(DebugMenu menu)
    {
        selected = null;
    }

    public override void Build(DebugMenu menu, DebugWidgets ui)
    {
        IReadOnlyList<BotDecision> bots = BotDecision.All;
        builtCount = bots.Count;

        if (bots.Count == 0)
        {
            ui.Line("No bots in the scene.");
            return;
        }

        if (!StillPresent(bots, selected))
            selected = null;

        ui.Header($"Bots ({bots.Count})");

        for (int i = 0; i < bots.Count; i++)
        {
            BotDecision bot = bots[i];

            ui.Button(
                () => bot == null ? "(gone)" : $"{(bot == selected ? "> " : "")}{bot.name}   {bot.ScoreLine()}",
                () =>
                {
                    selected = bot;
                    ui.RequestRebuild();
                });
        }

        if (selected == null)
        {
            ui.Line("Pick a bot to tune it.");
            return;
        }

        BotDecision s = selected;

        ui.Header($"Weights — {s.name}");

        ui.Slider("Hold", 0f, 3f, () => s.HoldWeight, v => s.HoldWeight = v);
        ui.Slider("Peek", 0f, 3f, () => s.PeekWeight, v => s.PeekWeight = v);
        ui.Slider("Push", 0f, 8f, () => s.PushWeight, v => s.PushWeight = v);

        ui.Header("Moving up");

        ui.Slider("Forward vs distance", 0f, 60f, () => s.Cover.ForwardPreference, v => s.Cover.ForwardPreference = v, 2f);
        ui.Line("Push decides whether to move; this decides where. Low hops to the nearest bunker ahead, high runs deep. Watch 'pick' on the HUD.");

        ui.BeginRow();
        LaneButton(ui, s, Lane.Any);
        LaneButton(ui, s, Lane.Left);
        LaneButton(ui, s, Lane.Centre);
        LaneButton(ui, s, Lane.Right);
        ui.EndRow();

        ui.Slider("Off-lane cost", 0f, 40f, () => s.Cover.OffLaneCost, v => s.Cover.OffLaneCost = v, 1f);
        ui.Line("Lane is left or right as seen from this bot's own end. Cost: metres of extra running a bunker one lane over counts as. Not copied to other bots.");

        ui.Header("Peeking");

        ui.Slider("Peek length", 0.5f, 6f, () => s.ExposureRamp, v => s.ExposureRamp = v, 0.25f);
        ui.Slider("Recovery", 0f, 3f, () => s.ExposureRecovery, v => s.ExposureRecovery = v, 0.1f);
        ui.Line("Peek length: seconds out before ducking back. Recovery: how fast that resets in cover.");

        ui.Header("Decisions");

        ui.Slider("Stickiness", 0f, 1f, () => s.Stickiness, v => s.Stickiness = v, 0.05f);
        ui.Line("Bonus for the current action. Higher means fewer changes of mind.");

        ui.Header("Role presets");

        ui.Button("Snake runner", () => s.SetWeights(0.6f, 1.2f, 6f));
        ui.Button("Laner", () => s.SetWeights(1f, 1f, 3f));
        ui.Button("Back anchor", () => s.SetWeights(1.5f, 0.9f, 0.5f));

        ui.Header("Apply");

        ui.Button("Copy to this team", () => CopyTo(BotDecision.All, s, sameTeamOnly: true));
        ui.Button("Copy to every bot", () => CopyTo(BotDecision.All, s, sameTeamOnly: false));

        // Runtime changes are lost when play mode ends. Print them so the
        // numbers that worked can be typed back into the Inspector.
        ui.Button("Log all values", () => LogAll(BotDecision.All));
    }

    private static void LaneButton(DebugWidgets ui, BotDecision bot, Lane lane)
    {
        string on = $"[{lane}]";
        string off = lane.ToString();
        ui.Button(() => bot.Cover.Lane == lane ? on : off, () => bot.Cover.Lane = lane);
    }

    private static bool StillPresent(IReadOnlyList<BotDecision> bots, BotDecision bot)
    {
        if (bot == null)
            return false;

        for (int i = 0; i < bots.Count; i++)
            if (bots[i] == bot)
                return true;

        return false;
    }

    private static void CopyTo(IReadOnlyList<BotDecision> bots, BotDecision source, bool sameTeamOnly)
    {
        for (int i = 0; i < bots.Count; i++)
        {
            BotDecision bot = bots[i];
            if (bot == source)
                continue;
            if (sameTeamOnly && bot.TeamId != source.TeamId)
                continue;

            bot.CopyTuningFrom(source);
        }
    }

    private static void LogAll(IReadOnlyList<BotDecision> bots)
    {
        for (int i = 0; i < bots.Count; i++)
        {
            BotDecision bot = bots[i];
            Debug.Log($"{bot.name} ({bot.TeamId})  {bot.TuningLine()}");
        }
    }
}
