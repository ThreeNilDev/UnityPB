using UnityEngine;

/*
 * Takes an eliminated body out of play until the next round starts.
 *
 * The Inspector lists cover what varies per body (input, brains, visuals).
 * The collider and hitboxes are handled here regardless, because every body
 * needs them gone: a dead one left solid blocks runs to cover, and one left
 * hittable soaks up paint meant for whoever is behind it.
 */
public class EliminationHandler : MonoBehaviour
{
    [SerializeField]
    private MonoBehaviour[] behavioursToDisable;

    [SerializeField]
    private GameObject[] objectsToHide;

    private CharacterController controller;
    private Combatant combatant;

    private void Awake()
    {
        TryGetComponent(out controller);
        TryGetComponent(out combatant);
    }

    private void OnEnable()
    {
        EventBus<PlayerEliminated>.Subscribe(HandleEliminated);
        EventBus<RoundStarted>.Subscribe(HandleRoundStarted);
    }

    private void OnDisable()
    {
        EventBus<PlayerEliminated>.Unsubscribe(HandleEliminated);
        EventBus<RoundStarted>.Unsubscribe(HandleRoundStarted);
    }

    private void HandleEliminated(PlayerEliminated e)
    {
        if (e.Victim != gameObject)
            return;
        SetActiveState(false);
    }

    private void HandleRoundStarted(RoundStarted e) => SetActiveState(true);

    private void SetActiveState(bool active)
    {
        foreach (MonoBehaviour behaviour in behavioursToDisable)
            if (behaviour != null)
                behaviour.enabled = active;

        foreach (GameObject obj in objectsToHide)
            if (obj != null)
                obj.SetActive(active);

        if (controller != null)
            controller.enabled = active;
        if (combatant != null)
            combatant.SetHitboxesActive(active);
    }
}
