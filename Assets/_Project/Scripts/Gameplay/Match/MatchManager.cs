using UnityEngine;

public class MatchManager : MonoBehaviour
{
    [SerializeField] private MatchRules rules;

    private int redScore;
    private int blueScore;
    private int roundsPlayed;
    private bool matchOver;

    public bool MatchOver => matchOver;
    public int RedScore => redScore;
    public int BlueScore => blueScore;

    private void OnEnable()  => EventBus<RoundEnded>.Subscribe(HandleRoundEnded);
    private void OnDisable() => EventBus<RoundEnded>.Unsubscribe(HandleRoundEnded);

    /// Back to 0-0 for a new match.
    public void ResetScores()
    {
        redScore = 0;
        blueScore = 0;
        roundsPlayed = 0;
        matchOver = false;
    }

    private void HandleRoundEnded(RoundEnded e)
    {
        if (matchOver) return;

        if (e.WinningTeam == (int)TeamId.Red) redScore++;
        else if (e.WinningTeam == (int)TeamId.Blue) blueScore++;

        roundsPlayed++;

        if (!rules.IsMatchOver(redScore, blueScore, roundsPlayed)) return;

        matchOver = true;
        EventBus<MatchEnded>.Raise(new MatchEnded
        {
            WinningTeam = rules.GetWinner(redScore, blueScore),
            RedScore = redScore,
            BlueScore = blueScore
        });
    }
}