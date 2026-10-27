using UnityEngine;

public class EliminationLogger : MonoBehaviour
{
    private void OnEnable()  => EventBus<PlayerEliminated>.Subscribe(Log);
    private void OnDisable() => EventBus<PlayerEliminated>.Unsubscribe(Log);

    private void Log(PlayerEliminated e) =>
        Debug.Log($"{e.Victim.name} eliminated by {(e.Shooter != null ? e.Shooter.name : "unknown")} ({e.Zone})");
}