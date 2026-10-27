using UnityEngine;

/*
 * Pulls the trigger through the state machine, exactly as the player's
 * fire button does — so a bot in cover can only shoot while peeked out,
 * with no extra code.
 *
 * Reaction delay, bursts and pauses are what stop it reading as a turret.
 */
public class BotFiring : MonoBehaviour
{
    [SerializeField]
    private BotVision vision;

    [SerializeField]
    private BotAim aim;

    [SerializeField]
    private PlayerStateMachine stateMachine;

    [SerializeField]
    private float reactionTime = 0.35f;

    [SerializeField]
    private float maxRange = 35f;

    [SerializeField]
    private Vector2 burstLength = new Vector2(0.3f, 0.8f);

    [SerializeField]
    private Vector2 pauseLength = new Vector2(0.4f, 1.2f);

    private float acquiredTime = -999f;
    private bool wasTracking;
    private bool inBurst;
    private float nextSwitchTime;

    private void Update()
    {
        bool tracking = vision.CanSeeTarget && InRange();

        if (!wasTracking && tracking)
            acquiredTime = Time.time;
        wasTracking = tracking;

        bool clear = tracking && aim.OnTarget && Time.time >= acquiredTime + reactionTime;

        if (clear)
        {
            if (Time.time >= nextSwitchTime)
            {
                inBurst = !inBurst;
                Vector2 range = inBurst ? burstLength : pauseLength;
                nextSwitchTime = Time.time + Random.Range(range.x, range.y);
            }
        }
        else
        {
            inBurst = false;
            nextSwitchTime = 0f;
        }

        stateMachine.SetFireIntent(inBurst);
        ReportGate();
    }

    private bool InRange()
    {
        if (vision.Target == null)
            return false;
        return (vision.Target.AimPoint - transform.position).sqrMagnitude < maxRange * maxRange;
    }

    private float DistanceToTarget() =>
        vision.Target != null ? Vector3.Distance(vision.Target.AimPoint, transform.position) : 0f;

    /// Names the first gate that is blocking the trigger. The checks must run
    /// in the same order as the gates in Update, or it reports the wrong one.
    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void ReportGate()
    {
        string reason;

        if (vision.Target == null)                         reason = "no target";
        else if (!vision.CanSeeTarget)                     reason = vision.RemembersTarget ? "lost sight" : "cannot see";
        else if (!InRange())                               reason = $"out of range ({DistanceToTarget():F0}m / {maxRange:F0}m)";
        else if (!aim.OnTarget)                            reason = "aim not settled";
        else if (Time.time < acquiredTime + reactionTime)  reason = $"reacting {acquiredTime + reactionTime - Time.time:F1}s";
        else                                               reason = inBurst ? "FIRING" : "pausing";

        DebugHud.Set(name, "fire", reason);
    }
}
