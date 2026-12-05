using UnityEngine;

public class Health : MonoBehaviour, IHittable
{
    [SerializeField]
    private int maxHits = 1;

    [SerializeField]
    private bool friendlyFire = false;

    private int hitsTaken;
    private bool isEliminated;

    public bool IsEliminated => isEliminated;

    public void ResetHealth()
    {
        hitsTaken = 0;
        isEliminated = false;
    }

    public void TakeHit(PaintballHit hit) => TakeHit(hit, HitZone.Torso);

    public void TakeHit(PaintballHit hit, HitZone zone)
    {
        if (isEliminated)
            return;
        if (!friendlyFire && !Team.AreEnemies(Team.TeamOf(hit.Shooter), Team.TeamOf(gameObject)))
            return;

        hitsTaken++;
        if (hitsTaken < maxHits)
            return;

        Eliminate(hit.Shooter, zone);
    }

    /// Take this body out with no shot behind it: falling out of the world
    /// now, fall damage and other environmental kills later. `cause` may be
    /// null, which reads as "unknown" everywhere the event is handled.
    ///
    /// Guarded the same way a hit is, so calling it twice raises one event.
    /// Returns whether this call was the one that did it.
    public bool Eliminate(GameObject cause, HitZone zone = HitZone.Torso)
    {
        if (isEliminated)
            return false;

        isEliminated = true;
        EventBus<PlayerEliminated>.Raise(
            new PlayerEliminated
            {
                Victim = gameObject,
                Shooter = cause,
                Zone = zone,
            }
        );

        return true;
    }
}
