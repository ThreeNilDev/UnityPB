using System.Collections.Generic;
using UnityEngine;

/*
 * Puts everyone back on their mark when a round starts. Without this a round
 * two begins wherever round one ended, which is why bot battles never looked
 * like matches.
 */
public class Spawner : MonoBehaviour
{
    [Tooltip("Applies each spawn point's role weights and lane. Off while tuning those live, " +
             "or every round overwrites them.")]
    [SerializeField] private bool applyRolePresets = true;

    private void OnEnable() => EventBus<RoundStarted>.Subscribe(OnRoundStarted);

    private void OnDisable() => EventBus<RoundStarted>.Unsubscribe(OnRoundStarted);

    private void OnRoundStarted(RoundStarted e) => PlaceEveryone();

    [ContextMenu("Place Everyone")]
    public void PlaceEveryone()
    {
        IReadOnlyList<Combatant> combatants = Combatant.All;
        IReadOnlyList<SpawnPoint> points = SpawnPoint.All;

        int redTaken = 0;
        int blueTaken = 0;

        for (int i = 0; i < combatants.Count; i++)
        {
            Combatant combatant = combatants[i];
            if (combatant.Spectating)
                continue;

            int index = combatant.TeamId == TeamId.Red ? redTaken++ : blueTaken++;
            SpawnPoint point = NthFor(points, combatant.TeamId, index);

            if (point == null)
            {
                Debug.LogWarning($"No spawn point {index} for {combatant.TeamId} — " +
                                 $"{combatant.name} left where it was.");
                continue;
            }

            Place(combatant, point);
        }
    }

    /// Put one body back on its own mark, leaving everybody else where they
    /// are. Used to recover someone who has fallen out of the world mid-round,
    /// where PlaceEveryone would drag the whole round back to the start line.
    ///
    /// It walks the same list in the same order as PlaceEveryone and counts
    /// the same way, so a body lands on the mark it would have had anyway
    /// rather than on whichever one happens to be first for its team.
    public bool PlaceOne(Combatant combatant)
    {
        if (combatant == null || combatant.Spectating)
            return false;

        IReadOnlyList<Combatant> combatants = Combatant.All;

        int redTaken = 0;
        int blueTaken = 0;

        for (int i = 0; i < combatants.Count; i++)
        {
            Combatant other = combatants[i];
            if (other == null || other.Spectating)
                continue;

            int index = other.TeamId == TeamId.Red ? redTaken++ : blueTaken++;
            if (other != combatant)
                continue;

            SpawnPoint point = NthFor(SpawnPoint.All, other.TeamId, index);
            if (point == null)
                return false;

            Place(other, point);
            return true;
        }

        return false;
    }

    private static SpawnPoint NthFor(IReadOnlyList<SpawnPoint> points, TeamId team, int index)
    {
        int seen = 0;
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].Team != team)
                continue;
            if (seen++ == index)
                return points[i];
        }
        return null;
    }

    private void Place(Combatant combatant, SpawnPoint point)
    {
        Transform body = combatant.transform;

        // A CharacterController overwrites transform writes on its next move,
        // so it has to be off while we teleport.
        CharacterController controller = combatant.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;

        if (wasEnabled)
            controller.enabled = false;

        body.SetPositionAndRotation(point.transform.position, point.transform.rotation);

        if (wasEnabled)
            controller.enabled = true;

        // Whatever cover they were attached to is now somewhere else entirely.
        PlayerStateMachine machine = combatant.GetComponent<PlayerStateMachine>();
        if (machine != null)
            machine.ResetToFree();

        if (!applyRolePresets)
            return;

        BotDecision decision = combatant.GetComponent<BotDecision>();
        if (decision == null)
            return;

        ApplyRole(decision, point.Role);
        decision.Cover.Lane = point.Lane;
    }

    private static void ApplyRole(BotDecision bot, BotRole role)
    {
        switch (role)
        {
            case BotRole.SnakeRunner:
                bot.SetWeights(0.6f, 1.2f, 6f);
                break;

            case BotRole.BackAnchor:
                bot.SetWeights(1.5f, 0.9f, 0.5f);
                break;

            default:
                bot.SetWeights(1f, 1f, 3f);
                break;
        }
    }
}