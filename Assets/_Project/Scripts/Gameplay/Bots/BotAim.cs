using UnityEngine;

/*
 * Turns the bot to face what BotVision can see, by feeding deltas into
 * PlayerLook exactly as the touch look area does for the player.
 *
 * Two things stop it being inhuman: a capped turn rate, and a slow
 * wandering aim error. Both are difficulty dials.
 */
public class BotAim : MonoBehaviour
{
    [SerializeField]
    private BotVision vision;

    [SerializeField]
    private PlayerLook look;

    [SerializeField]
    private Transform eye;

    [SerializeField]
    private float turnSpeed = 220f; // degrees per second

    [SerializeField]
    private float aimWobble = 3f; // degrees of error

    [SerializeField]
    private float wobbleSpeed = 0.6f;

    [SerializeField]
    private float onTargetAngle = 3f;

    public bool OnTarget { get; private set; }

    private Vector3? aimPoint;

    public void AimAt(Vector3 worldPoint) => aimPoint = worldPoint;

    public void StopAiming() => aimPoint = null;

    private float seedA,
        seedB;

    private void Awake()
    {
        seedA = Random.value * 100f;
        seedB = Random.value * 100f;
    }

    private void Update()
    {
        if (aimPoint == null)
        {
            OnTarget = false;
            DebugHud.Set(name, "aim", "idle");
            return;
        }

        Vector3 offset = aimPoint.Value - eye.position;
        if (offset.sqrMagnitude < 0.01f)
            return;

        Vector3 direction = offset.normalized;
        float t = Time.time * wobbleSpeed;

        float desiredYaw =
            Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg
            + (Mathf.PerlinNoise(seedA + t, 0f) - 0.5f) * 2f * aimWobble;

        float desiredPitch =
            -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg
            + (Mathf.PerlinNoise(seedB + t, 0f) - 0.5f) * 2f * aimWobble;

        float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, desiredYaw);
        float pitchDelta = desiredPitch - look.Pitch;

        float maxStep = turnSpeed * Time.deltaTime;
        float yawStep = Mathf.Clamp(yawDelta, -maxStep, maxStep);
        float pitchStep = Mathf.Clamp(pitchDelta, -maxStep, maxStep);

        look.AddLook(new Vector2(yawStep, -pitchStep));

        OnTarget = Mathf.Abs(yawDelta) < onTargetAngle && Mathf.Abs(pitchDelta) < onTargetAngle;

        DebugHud.Set(name, "aim", OnTarget ? "on target" : "turning");
    }
}
