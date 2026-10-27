using UnityEngine;

/*
 * What a bot has heard recently. Decides nothing — it records where the
 * last relevant noise came from and how long ago.
 *
 * Being hit is better information than hearing a shot, so it overwrites.
 */
public class BotHearing : MonoBehaviour
{
    [SerializeField]
    private float hearingRange = 25f;

    [SerializeField]
    private float alertMemory = 4f;
    private Team ownTeam;

    public Vector3 LastSoundPosition { get; private set; }
    public float LastSoundTime { get; private set; } = -999f;
    public bool HasRecentSound => Time.time - LastSoundTime < alertMemory;

    private void Awake() => ownTeam = GetComponentInParent<Team>();

    private void OnEnable()
    {
        EventBus<ShotFired>.Subscribe(OnShotFired);
        EventBus<PaintballHit>.Subscribe(OnPaintballHit);
    }

    private void OnDisable()
    {
        EventBus<ShotFired>.Unsubscribe(OnShotFired);
        EventBus<PaintballHit>.Unsubscribe(OnPaintballHit);
    }

    private void OnShotFired(ShotFired e)
    {
        if (e.Shooter == gameObject)
            return;

        TeamId mine = ownTeam != null ? ownTeam.Id : TeamId.None;
        if (!Team.AreEnemies(e.ShooterTeam, mine))
            return;

        if ((e.Origin - transform.position).sqrMagnitude > hearingRange * hearingRange)
            return;

        Note(e.Origin);
    }

    private void OnPaintballHit(PaintballHit e)
    {
        if (e.Target == null || !e.Target.transform.IsChildOf(transform))
            return;
        if (e.Shooter == null)
            return;

        Note(e.Shooter.transform.position);
    }

    private void Note(Vector3 position)
    {
        LastSoundPosition = position;
        LastSoundTime = Time.time;
    }
}
