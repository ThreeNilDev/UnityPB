using UnityEngine;

/*
 * The score, a way to start again without relaunching the app, and the
 * settings for leaving bot matches running back to back.
 */
public class MatchPanel : DebugPanel
{
    private MatchManager match;
    private RoundManager rounds;

    public override string Title => "Match";

    public override void Build(DebugMenu menu, DebugWidgets ui)
    {
        if (match == null)
            match = Object.FindAnyObjectByType<MatchManager>();
        if (rounds == null)
            rounds = Object.FindAnyObjectByType<RoundManager>();

        ui.Header("Score");

        if (match == null)
            ui.Line("No MatchManager in the scene.");
        else
            ui.Line(() => match.MatchOver
                ? $"Match over — red {match.RedScore} : blue {match.BlueScore}"
                : $"red {match.RedScore} : blue {match.BlueScore}");

        ui.Header("Restart");

        ui.Button("Restart match", () => EventBus<MatchRestartRequested>.Raise(new MatchRestartRequested()));
        ui.Line("Back to round one at 0-0, everyone revived and sent to their spawn points.");

        ui.Header("Back-to-back matches");

        if (rounds == null)
        {
            ui.Line("No RoundManager in the scene.");
        }
        else
        {
            ui.Slider("Auto-restart (s)", 0f, 30f, () => rounds.AutoRestartDelay, v => rounds.AutoRestartDelay = v, 1f);
            ui.Line("0 is off. Otherwise a new match starts this long after one ends.");
        }

        ui.Line(() => LogFile.CurrentPath != null
            ? $"Log file: {LogFile.CurrentPath}"
            : "Log file: off (add a LogFile component to save logs).");
    }
}
