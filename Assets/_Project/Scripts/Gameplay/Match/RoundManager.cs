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

    [Tooltip("Seconds a round runs before it is called a draw. 0 is no limit, which is how rounds worked until the clock existed: they ended only by elimination.")]
    [SerializeField]
    private float roundLength = 180f;

    [Tooltip("With fewer than two teams in the round, run as free roam: no winner, no round end, and respawn instead of waiting. For testing on your own.")]
    [SerializeField]
    private bool freeRoamWhenAlone = true;

    [Tooltip("Free roam only. Seconds before a body that went down is put back in play.")]
    [SerializeField]
    private float respawnDelay = 1f;

    [Tooltip("Seconds after a match ends before the next starts by itself. 0 waits for Play again. For running bot matches back to back.")]
    [SerializeField]
    private float autoRestartDelay = 0f;

    [SerializeField]
    private MatchManager match;

    private readonly List<Combatant> roster = new List<Combatant>();
    private readonly StringBuilder text = new StringBuilder();

    private float roundStartTime;
    private bool roundActive;
    private bool freeRoam;
    private int roundNumber;
    private int matchNumber;

    public float AutoRestartDelay
    {
        get => autoRestartDelay;
        set => autoRestartDelay = Mathf.Max(0f, value);
    }

    /// Whether there is a clock to show at all. Free roam has none by
    /// design — nothing ends a round there — and a length of 0 means the old
    /// behaviour, where only an elimination ends one.
    public bool RoundTimed => roundActive && !freeRoam && roundLength > 0f;

    /// Seconds left in the round, or 0 when there is no clock. Worked out
    /// from the start time rather than counted down in Update: nothing has to
    /// tick it, it cannot drift, and under Fusion the only state that has to
    /// be [Networked] is the tick the round started on.
    public float RoundTimeRemaining =>
        RoundTimed ? Mathf.Max(0f, roundLength - (Time.time - roundStartTime)) : 0f;

    /// Whether a round is running at all, timed or not. Free roam counts:
    /// there is no deadline there, but there is still a round in progress.
    public bool RoundRunning => roundActive;

    /// How long the round has been going. The counterpart to
    /// RoundTimeRemaining, for free roam and for a round length of 0, where
    /// there is nothing to count down to but how long you have been at it is
    /// still worth showing. Derived the same way, so the two cannot disagree.
    public float RoundElapsed => roundActive ? Mathf.Max(0f, Time.time - roundStartTime) : 0f;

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
        {
            CheckForWinner(backstop: true);
            CheckForTimeout();
        }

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

        // One team on the field means there is nothing to win, so the winner
        // check would end the round the instant it started, and then again
        // every endDelay for ever. That is what made testing alone impossible.
        freeRoam = freeRoamWhenAlone && TeamsInRoster() < 2;

        EventBus<RoundStarted>.Raise(new RoundStarted { RoundNumber = roundNumber });

        Debug.Log($"Round {roundNumber} roster — {Status()}");
        UpdateAliveHud();

        if (freeRoam)
        {
            Debug.Log(
                $"Round {roundNumber} is FREE ROAM: one team on the field, so nothing " +
                "ends it. Tick the Bots object back on in the Hierarchy for real rounds.");
            return;
        }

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

        if (freeRoam)
        {
            StartCoroutine(Respawn(victim));
            return;
        }

        CheckForWinner(backstop: false);
    }

    private void CheckForWinner(bool backstop)
    {
        // Nothing to win, and nothing to end. Checked here as well as at the
        // call sites because Update polls this every frame as a backstop.
        if (freeRoam)
            return;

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

    /// Time runs out and nobody has won, so the round is a draw.
    ///
    /// Deliberately not "whoever has most bodies left wins". That is a real
    /// decision about how rounds are played — it rewards sitting on a lead —
    /// and not one to smuggle in behind a clock. MatchManager already scores
    /// anything that is not Red or Blue as nothing, so a draw needed no code
    /// of its own over there.
    private void CheckForTimeout()
    {
        // RoundTimed is false the moment a round ends, so a round the winner
        // check has just finished cannot also time out in the same frame.
        if (!RoundTimed || RoundTimeRemaining > 0f)
            return;

        Debug.Log($"Round {roundNumber} ran out of time — a draw. {Status()}");
        EndRound(TeamId.None);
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

    /// How many of the two teams have anybody in this round at all. Two means
    /// a real match; one, or none, means there is nobody to play against.
    private int TeamsInRoster()
    {
        bool red = false;
        bool blue = false;
        for (int i = 0; i < roster.Count; i++)
        {
            if (roster[i].TeamId == TeamId.Red)
                red = true;
            else if (roster[i].TeamId == TeamId.Blue)
                blue = true;
        }

        return (red ? 1 : 0) + (blue ? 1 : 0);
    }

    /// In free roam there is nobody to lose to, so going down — off a ledge,
    /// or to your own paint — must not end anything. RoundStarted is the right
    /// event to put someone back with: every listener already treats it as
    /// "health back, components back on, everyone on their marks", which is
    /// exactly a respawn. The round number deliberately does not move.
    private IEnumerator Respawn(Combatant victim)
    {
        Debug.Log($"{victim.name} went down in free roam — respawning.");
        yield return new WaitForSeconds(respawnDelay);

        for (int i = 0; i < roster.Count; i++)
            if (roster[i] != null)
                roster[i].Health.ResetHealth();

        EventBus<RoundStarted>.Raise(new RoundStarted { RoundNumber = roundNumber });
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

        if (freeRoam)
            return $"FREE ROAM · {Time.time - roundStartTime:F0}s · no bots, nothing to win";

        // Counting down when there is something to count down to, and up when
        // there is not, so the number always means what it looks like.
        string clock = RoundTimed
            ? $"{RoundTimeRemaining:F0}s left"
            : $"{Time.time - roundStartTime:F0}s";

        return roundActive
            ? $"M{matchNumber} R{roundNumber} · {clock} · red {AliveOn(TeamId.Red)} blue {AliveOn(TeamId.Blue)}{score}"
            : $"M{matchNumber} R{roundNumber} · between rounds{score}";
    }
}
