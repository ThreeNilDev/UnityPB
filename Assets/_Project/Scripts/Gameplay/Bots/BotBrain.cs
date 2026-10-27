using UnityEngine;

/*
 * Decides what the bot pays attention to, in priority order:
 * something it can see, then the last thing it heard, then the lane
 * it was told to watch.
 */
public class BotBrain : MonoBehaviour
{
    [SerializeField]
    private BotVision vision;

    [SerializeField]
    private BotHearing hearing;

    [SerializeField]
    private BotAim aim;

    [SerializeField]
    private Transform watchPoint;

    [SerializeField, Required]
    private Transform eye;

    [SerializeField]
    private Marker marker;

    [SerializeField, Range(0f, 1f)]
    private float leadSkill = 1f;

    [SerializeField]
    private PlayerStateMachine stateMachine;

    private void Update()
    {
        // stateMachine.SetKnownThreat(
        //     vision.RemembersTarget ? vision.LastKnownPosition : (Vector3?)null
        // );
        stateMachine.SetKnownThreat(
            vision.RemembersTarget ? vision.LastKnownPosition
            : hearing.HasRecentSound ? hearing.LastSoundPosition
            : (Vector3?)null
        );
        if (vision.RemembersTarget)
        {
            Vector3 point = vision.LastKnownPosition;

            if (vision.CanSeeTarget && vision.Target != null && marker != null)
                point = Ballistics.PredictAimPoint(
                    eye.position,
                    point,
                    vision.Target.Velocity * leadSkill,
                    marker.Data.MuzzleVelocity,
                    marker.Data.Gravity
                );

            aim.AimAt(point);
        }
        else if (hearing.HasRecentSound)
            aim.AimAt(hearing.LastSoundPosition);
        else if (watchPoint != null)
            aim.AimAt(watchPoint.position);
        else
            aim.StopAiming();

        string sense =
            vision.CanSeeTarget ? $"sees {vision.Target.name}"
            : vision.RemembersTarget ? "remembers"
            : hearing.HasRecentSound ? "heard"
            : "blind";

        DebugHud.Set(name, "sense", sense);
    }
}
