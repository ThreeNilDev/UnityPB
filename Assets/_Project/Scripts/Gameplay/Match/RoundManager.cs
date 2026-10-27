using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/*
 * Runs rounds: starts them, decides when one is over, and starts the next
 * until the match is.
 *
 * Who is still in is read from the round's roster each time, not kept as a
 * running count. A count is only right if it hears every elimination exactly
 * once; one missed or doubled event left it wrong for the rest of the round,
 * and the round never ended. As a backstop, Update checks the roster too, and
 * logs a warning if that is what ended a round, because it means an
 * elimination event went missing.
 *
 * Every elimination logs the whole roster with each player's in/out status.
 */
public class RoundManager : MonoBehaviour
{
    [SerializeField]
    private float startDelay = 1f;

    [SerializeField]
    private float endDelay = 3f;

    [Tooltip("Seconds after a match ends before the next starts by itself. 0 waits for Play again. For running bot matches back to back.")]
    [SerializeField]
    private float autoRestartDelay = 0f;

    [SerializeField]
    private MatchManager match;

    private readonly List<Combatant> roster = new List<Combatant>();
    private readonly StringBuilder text = new StringBuilder();

    private float roundStartTime;
    private bool roundActive;
    private int roundNumber;
    private int matchNumber;

    public float AutoRestartDelay
    {
        get => autoRestartDelay;
        set => autoRestartDelay = Mathf.Max(0f, value);
    }

    private void OnEnable()
    {
        EventBus<PlayerEliminated>.Subscribe(HandleEliminated);
        EventBus<MatchRestartRequested>.Subscribe(HandleRestart);
    }

    private void OnDisable()
    {
        EventBus<PlayerEliminated>.Unsubscribe(HandleEliminated);
        EventBus<MatchRestartRequested>.Unsubscribe(HandleRestart);
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(startDelay);
        StartMatch();
    }

    private void Update()
    {
        if (roundActive)
            CheckForWinner(backstop: true);

        DebugHud.Set("round", RoundLine());
    }

    // ---- matches ----

    private void StartMatch()
    {
        matchNumber++;
        roundNumber = 0;

        if (match != null)
            match.ResetScores();

        Debug.Log($"===== Match {matchNumber} started =====");
        BeginRound();
    }

    /// Whatever was waiting to start the next round is cancelled first, so a
    /// restart pressed between rounds can't start two. BeginRound revives
    /// everyone, mid-round or not.
    private void HandleRestart(MatchRestartRequested e)
    {
        StopAllCoroutines();
        roundActive = false;
        StartMatch();
    }

    // ---- rounds ----

    private void BeginRound()
    {
        roundStartTime = Time.time;
        roster.Clear();

        IReadOnlyList<Combatant> players = Combatant.All;
        for (int i = 0; i < players.Count; i++)
        {
            Combatant c = players[i];
            c.Health.ResetHealth();

            // Spectators and unassigned players aren't part of the round.
            if (c.Spectating || c.TeamId == TeamId.None)
                continue;

            roster.Add(c);
        }

        roundNumber++;
        roundActive = true;

        EventBus<RoundStarted>.Raise(new RoundStarted { RoundNumber = roundNumber });

        Debug.Log($"Round {roundNumber} roster — {Status()}");
        UpdateAliveHud();

        // Otherwise the backstop ends the round at once and blames a missed elimination.
        if (AliveOn(TeamId.Red) == 0 || AliveOn(TeamId.Blue) == 0)
            Debug.LogWarning($"Round {roundNumber} has a team with nobody in it (all spectating, or no team set).");
    }

    private void HandleEliminated(PlayerEliminated e)
    {
        if (!roundActive)
        {
            Debug.Log($"elim ignored ({e.Victim.name}): round not active");
            return;
        }

        Combatant victim = e.Victim.GetComponent<Combatant>();
        if (victim == null || !roster.Contains(victim))
        {
            Debug.Log($"elim ignored ({e.Victim.name}): not in this round's roster");
            return;
        }

        Debug.Log($"{e.Victim.name} ({victim.TeamId}) out — {Status()}");
        UpdateAliveHud();

        CheckForWinner(backstop: false);
    }

    private void CheckForWinner(bool backstop)
    {
        int red = AliveOn(TeamId.Red);
        int blue = AliveOn(TeamId.Blue);

        if (red > 0 && blue > 0)
            return;

        if (backstop)
            Debug.LogWarning(
                $"Round {roundNumber} ended by the roster check, not an elimination event: " +
                $"an elimination was missed. {Status()}");

        EndRound(red > 0 ? TeamId.Red : TeamId.Blue);
    }

    private void EndRound(TeamId winner)
    {
        roundActive = false;
        EventBus<RoundEnded>.Raise(new RoundEnded { WinningTeam = (int)winner });
        StartCoroutine(NextRound());
    }

    private IEnumerator NextRound()
    {
        yield return new WaitForSeconds(endDelay);

        if (match == null || !match.MatchOver)
        {
            BeginRound();
            yield break;
        }

        if (autoRestartDelay <= 0f)
            yield break;

        yield return new WaitForSeconds(autoRestartDelay);
        StartMatch();
    }

    // ---- who is in ----

    /// Still in: not eliminated, and not switched to spectating mid-round.
    private static bool IsIn(Combatant c) => c != null && !c.IsEliminated && !c.Spectating;

    private int AliveOn(TeamId team)
    {
        int alive = 0;
        for (int i = 0; i < roster.Count; i++)
            if (IsIn(roster[i]) && roster[i].TeamId == team)
                alive++;

        return alive;
    }

    /// e.g. "red 1 in [Bot Red: in, Bot Red (1): OUT]  |  blue 2 in [...]"
    private string Status()
    {
        text.Clear();
        AppendTeam(TeamId.Red, compact: false);
        text.Append("  |  ");
        AppendTeam(TeamId.Blue, compact: false);
        return text.ToString();
    }

    /// Only the names still in, for the HUD where space is short.
    private void UpdateAliveHud()
    {
        text.Clear();
        AppendTeam(TeamId.Red, compact: true);
        text.Append("  |  ");
        AppendTeam(TeamId.Blue, compact: true);
        DebugHud.Set("alive", text.ToString());
    }

    private void AppendTeam(TeamId team, bool compact)
    {
        text.Append(team == TeamId.Red ? "red " : "blue ")
            .Append(AliveOn(team))
            .Append(compact ? ": " : " in [");

        bool first = true;
        for (int i = 0; i < roster.Count; i++)
        {
            Combatant c = roster[i];
            if (c == null || c.TeamId != team)
                continue;
            if (compact && !IsIn(c))
                continue;

            if (!first)
                text.Append(", ");
            first = false;

            text.Append(c.name);
            if (!compact)
                text.Append(IsIn(c) ? ": in" : ": OUT");
        }

        if (first)
            text.Append("nobody");

        if (!compact)
            text.Append(']');
    }

    /// The match score is always shown: when the match ends, no more rounds
    /// start and nothing else on screen says why.
    private string RoundLine()
    {
        if (match != null && match.MatchOver)
            return $"MATCH {matchNumber} OVER — red {match.RedScore} : blue {match.BlueScore}";

        string score = match != null ? $" · score {match.RedScore}-{match.BlueScore}" : "";

        return roundActive
            ? $"M{matchNumber} R{roundNumber} · {Time.time - roundStartTime:F0}s · red {AliveOn(TeamId.Red)} blue {AliveOn(TeamId.Blue)}{score}"
            : $"M{matchNumber} R{roundNumber} · between rounds{score}";
    }
}
