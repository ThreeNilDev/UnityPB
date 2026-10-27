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

    private Team ownTeam;

    private void Awake() => ownTeam = GetComponentInParent<Team>();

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
        // Health.TakeHit — cache your own team in Awake rather than looking it up
        if (!friendlyFire && !Team.AreEnemies(Team.TeamOf(hit.Shooter), Team.TeamOf(gameObject)))
            return;

        hitsTaken++;
        if (hitsTaken < maxHits)
            return;

        isEliminated = true;
        EventBus<PlayerEliminated>.Raise(
            new PlayerEliminated
            {
                Victim = gameObject,
                Shooter = hit.Shooter,
                Zone = zone,
            }
        );

        TeamId mine = ownTeam != null ? ownTeam.Id : TeamId.None;
        if (!friendlyFire && !Team.AreEnemies(Team.TeamOf(hit.Shooter), mine))
            return;
    }
}
