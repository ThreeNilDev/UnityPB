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
    private void LogRoundEnd(RoundEnded e)     => Debug.Log($"Round won by {(TeamId)e.WinningTeam}");
    private void LogMatchEnd(MatchEnded e)     => Debug.Log($"MATCH OVER — Red {e.RedScore} : {e.BlueScore} Blue");
}