using UnityEngine;

public class MatchLogger : MonoBehaviour
{
    private void OnEnable()
    {
        EventBus<RoundStarted>.Subscribe(LogRoundStart);
        EventBus<RoundEnded>.Subscribe(LogRoundEnd);
        EventBus<MatchEnded>.Subscribe(LogMatchEnd);
    }

    private void OnDisable()
    {
        EventBus<RoundStarted>.Unsubscribe(LogRoundStart);
        EventBus<RoundEnded>.Unsubscribe(LogRoundEnd);
        EventBus<MatchEnded>.Unsubscribe(LogMatchEnd);
    }

    private void LogRoundStart(RoundStarted e) => Debug.Log($"Round {e.RoundNumber} started");

    /// A draw is a real outcome now that rounds can run out of time, and
    /// "Round won by None" was a confusing way to report one.
    private void LogRoundEnd(RoundEnded e) => Debug.Log(
        e.WinningTeam == (int)TeamId.None
            ? "Round drawn — nobody won before the clock ran out"
            : $"Round won by {(TeamId)e.WinningTeam}");

    private void LogMatchEnd(MatchEnded e)     => Debug.Log($"MATCH OVER — Red {e.RedScore} : {e.BlueScore} Blue");
}