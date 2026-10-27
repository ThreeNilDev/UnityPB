using UnityEngine;

public class Team : MonoBehaviour
{
    [SerializeField] private TeamId id = TeamId.None;

    public TeamId Id => id;
    public void SetTeam(TeamId newId) => id = newId;

    /// The rule. Unknown teams are treated as hostile, so a barrel or an
    /// unassigned dummy still reacts to being shot.
    public static bool AreEnemies(TeamId a, TeamId b)
    {
        if (a == TeamId.None || b == TeamId.None) return true;
        return a != b;
    }

    /// Searches up the hierarchy. Costs two component lookups, so cache
    /// the result rather than calling it per frame.
    public static TeamId TeamOf(GameObject go)
    {
        if (go == null) return TeamId.None;

        Team team = go.GetComponentInParent<Team>();
        return team != null ? team.Id : TeamId.None;
    }
}