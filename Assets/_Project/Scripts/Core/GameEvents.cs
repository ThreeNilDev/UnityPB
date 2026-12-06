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

    /// What this shot takes off, after range falloff and *before* the hit
    /// zone multiplier. The projectile works it out, because it is the only
    /// thing that knows how far it flew; Health applies the zone, because it
    /// is the only thing told where it landed.
    public float Damage;

    /// Metres from muzzle to impact. Carried so anything reading the hit —
    /// a damage number, a hit marker, a log — can say how far it was without
    /// having to find the weapon that fired it.
    public float Distance;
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
