using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Team))]
public class Combatant : MonoBehaviour
{
    // Every stance set, active or not. Gathered rather than assigned, because
    // a hand-filled array silently misses sets added later.
    private Hitbox[] hitboxes;

    private static readonly List<Combatant> all = new List<Combatant>();
    public static IReadOnlyList<Combatant> All => all;

    private Health health;
    private Team team;
    private Vector3 lastPosition;

    public Health Health => health;
    public TeamId TeamId => team.Id;
    public bool IsEliminated => health.IsEliminated;
    public IReadOnlyList<Hitbox> Hitboxes => hitboxes;

    [SerializeField]
    private GameObject hitboxRoot;

    [SerializeField]
    private GameObject visual;
    public Vector3 Velocity { get; private set; }

    [SerializeField]
    private bool spectating;

    public bool Spectating => spectating;
    public bool InPlay => !spectating && !health.IsEliminated;

    /// The active torso if there is one, otherwise any active part.
    public Vector3 AimPoint
    {
        get
        {
            Hitbox fallback = null;
            for (int i = 0; i < hitboxes.Length; i++)
            {
                Hitbox part = hitboxes[i];
                if (part == null || !part.isActiveAndEnabled)
                    continue;
                if (part.Zone == HitZone.Torso)
                    return part.Center;
                if (fallback == null)
                    fallback = part;
            }
            return fallback != null ? fallback.Center : transform.position + Vector3.up;
        }
    }

    private void Awake()
    {
        health = GetComponent<Health>();
        team = GetComponent<Team>();
        hitboxes = GetComponentsInChildren<Hitbox>(true);
        all.Add(this);

        SetSpectating(spectating);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        DebugHud.Clear(name);
    }

    private void Start() => lastPosition = transform.position;

    private void Update()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 raw = (transform.position - lastPosition) / dt;
        Velocity = Vector3.Lerp(Velocity, raw, 10f * dt);
        lastPosition = transform.position;
    }

    public void SetSpectating(bool value)
    {
        spectating = value;
        if (hitboxRoot != null)
            hitboxRoot.SetActive(!value);
        if (visual != null)
            visual.SetActive(!value);
    }

    /// Switches the whole hitbox hierarchy, leaving the stance sets beneath it
    /// as PlayerStance last set them.
    public void SetHitboxesActive(bool active)
    {
        if (hitboxRoot == null)
        {
            Debug.LogWarning($"{name}: no Hitbox Root assigned, so its hitboxes stay live when it is out.", this);
            return;
        }

        hitboxRoot.SetActive(active && !spectating);
    }

    public bool IsEnemyOf(Combatant other) =>
        other != null && Team.AreEnemies(TeamId, other.TeamId);
}
