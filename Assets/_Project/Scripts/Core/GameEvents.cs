using UnityEngine;

public struct PlayerEliminated
{
    public GameObject Victim;
    public GameObject Shooter;
    public HitZone Zone;
}

public struct RoundEnded
{
    public int WinningTeam;
}

public struct PaintballHit
{
    public Vector3 Point;
    public Vector3 Normal;
    public GameObject Target;
    public GameObject Shooter;
}

public struct RoundStarted
{
    public int RoundNumber;
}
public struct MatchEnded
{
    public int WinningTeam;
    public int RedScore;
    public int BlueScore;
}

/// Asks for a fresh match from round one. Raised by the match-over screen and
/// the debug menu; RoundManager carries it out.
public struct MatchRestartRequested { }

public struct ShotFired
{
    public Vector3 Origin;
    public GameObject Shooter;
    public TeamId ShooterTeam;
}
