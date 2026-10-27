using UnityEngine;

[CreateAssetMenu(menuName = "Paintball/Match Rules")]
public class MatchRules : ScriptableObject
{
    [SerializeField] private int roundsToWin = 4;
    [SerializeField] private int maxRegulationRounds = 6;
    [SerializeField] private bool clinchEarly = true;

    public int RoundsToWin => roundsToWin;
    public int MaxRegulationRounds => maxRegulationRounds;
    public bool ClinchEarly => clinchEarly;

    public bool IsMatchOver(int redScore, int blueScore, int roundsPlayed)
    {
        if (clinchEarly)
        {
            if (redScore >= roundsToWin || blueScore >= roundsToWin) return true;
        }

        return roundsPlayed >= maxRegulationRounds;
    }

    public int GetWinner(int redScore, int blueScore)
    {
        if (redScore > blueScore) return (int)TeamId.Red;
        if (blueScore > redScore) return (int)TeamId.Blue;
        return (int)TeamId.None;
    }
}