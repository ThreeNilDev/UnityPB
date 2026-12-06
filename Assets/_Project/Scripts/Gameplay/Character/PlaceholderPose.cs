using UnityEngine;

/*
 * Poses the generated mannequin by hand while it has no animation clips.
 *
 * It exists so that per-body-part damage can be tested today. The hitboxes
 * ride on the bones, so a body that stood in a T-pose would have its arms
 * sticking out sideways as a pair of free targets, and a crouch or prone that
 * did not move the bones would leave the hitboxes standing up while the
 * camera went down. This keeps the shape that can be shot roughly the shape
 * of a person doing what the body is doing — standing, walking, crouched,
 * lying down, in the air — and holding a gun in front, so the arms cover a
 * little of the chest the way they would on a real model.
 *
 * Crude on purpose. It is sine waves on a handful of joints, and it stops the
 * moment any real clip is assigned (CharacterAnimator switches it off and
 * turns the Animator on). It only understands the mannequin's own skeleton,
 * whose bones all rest at identity rotation with +X right, +Y up and +Z
 * forward; on a Mixamo or Kinect rig the bone axes differ and these angles
 * would bend the wrong way, which is why it is not used there.
 *
 * Every delta is applied on top of the rest pose captured in Awake, every
 * frame, so nothing accumulates and nothing drifts.
 */
public class PlaceholderPose : MonoBehaviour
{
    [SerializeField]
    private CharacterAnimator driver;

    [Header("Bones")]
    [SerializeField] private Transform hips;
    [SerializeField] private Transform spine;
    [SerializeField] private Transform chest;
    [SerializeField] private Transform neck;
    [SerializeField] private Transform leftUpperArm;
    [SerializeField] private Transform leftLowerArm;
    [SerializeField] private Transform rightUpperArm;
    [SerializeField] private Transform rightLowerArm;
    [SerializeField] private Transform leftUpperLeg;
    [SerializeField] private Transform leftLowerLeg;
    [SerializeField] private Transform rightUpperLeg;
    [SerializeField] private Transform rightLowerLeg;

    [Header("Shape")]
    [Tooltip("Metres travelled per full stride cycle (two steps).")]
    [SerializeField] private float strideLength = 1.6f;

    [Tooltip("How fast a stance change blends, in seconds. Matches StanceSettings' transition.")]
    [SerializeField] private float stanceBlendTime = 0.25f;

    [Tooltip("How far the hips drop when crouched, in metres. Puts the head near the crouched camera, 1 m above the feet.")]
    [SerializeField] private float crouchDrop = 0.45f;

    [Tooltip("How high the hips sit off the floor when prone, in metres.")]
    [SerializeField] private float proneHipHeight = 0.15f;

    [Tooltip("How far back the hips move when prone, so the head lands just ahead of the camera rather than metres in front of it.")]
    [SerializeField] private float proneHipsBack = 0.35f;

    [Tooltip("How much of the look pitch the chest follows, so the head hitbox goes roughly where the eyes are looking.")]
    [SerializeField, Range(0f, 1f)] private float pitchFollow = 0.5f;

    private Transform[] bones;
    private Quaternion[] restRotations;
    private Vector3 hipsRest;

    private float crouchW, proneW, airW;
    private float phase;
    private float gestureT = 1f;
    private int seenGestures;

    private void Awake()
    {
        bones = new[]
        {
            hips, spine, chest, neck,
            leftUpperArm, leftLowerArm, rightUpperArm, rightLowerArm,
            leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg,
        };
        restRotations = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            restRotations[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
        if (hips != null)
            hipsRest = hips.localPosition;
    }

    private void OnDisable()
    {
        // Hand the bones back as found, so an Animator taking over starts
        // from the rest pose and not from a frozen mid-stride.
        if (bones == null)
            return;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] != null)
                bones[i].localRotation = restRotations[i];
        if (hips != null)
            hips.localPosition = hipsRest;
    }

    private void LateUpdate()
    {
        if (driver == null || hips == null)
            return;

        float dt = Time.deltaTime;
        float rate = dt / Mathf.Max(0.01f, stanceBlendTime);

        crouchW = Mathf.MoveTowards(crouchW, driver.CurrentStance == Stance.Crouched ? 1f : 0f, rate);
        proneW = Mathf.MoveTowards(proneW, driver.CurrentStance == Stance.Prone ? 1f : 0f, rate);
        airW = Mathf.MoveTowards(airW, driver.Airborne ? 1f : 0f, dt / 0.15f);
        float standW = Mathf.Clamp01(1f - crouchW - proneW);

        if (driver.Gestures != seenGestures)
        {
            seenGestures = driver.Gestures;
            gestureT = 0f;
        }
        gestureT = Mathf.Min(1f, gestureT + dt / 0.6f);

        // ---- gait
        Vector3 v = driver.LocalVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        phase += (speed / Mathf.Max(0.1f, strideLength)) * Mathf.PI * 2f * dt * (1f - airW);
        if (phase > Mathf.PI * 2f)
            phase -= Mathf.PI * 2f;

        // Swing scales up with speed and is smaller crouched; prone crawls.
        float swing = Mathf.Lerp(0f, 35f, Mathf.Clamp01(speed / 5f)) * (standW + 0.6f * crouchW + 0.4f * proneW);
        if (speed < 0.1f)
            swing = 0f;

        // The legs swing toward where the body is moving, so a strafe steps
        // sideways rather than walking forward on the spot.
        Vector3 dir = speed > 0.1f ? new Vector3(v.x, 0f, v.z) / speed : Vector3.forward;
        Vector3 swingAxis = Vector3.Cross(Vector3.up, dir);

        float s = Mathf.Sin(phase);
        float c = Mathf.Cos(phase);

        // ---- hips and spine
        hips.localPosition = hipsRest + new Vector3(
            0f,
            -crouchDrop * crouchW - (hipsRest.y - proneHipHeight) * proneW,
            -0.1f * crouchW - proneHipsBack * proneW);
        Set(0, Quaternion.Euler(90f * proneW, 0f, 0f));

        float pitch = driver.LookPitch * pitchFollow * (1f - proneW);
        Set(1, Quaternion.Euler(25f * crouchW, 0f, 0f));
        Set(2, Quaternion.Euler(20f * crouchW + pitch, 0f, 0f));
        // Lying face down, the head tips back to look ahead.
        Set(3, Quaternion.Euler(-70f * proneW, 0f, 0f));

        // ---- legs
        float thighBase = -60f * crouchW - 35f * airW * (1f - proneW);
        float kneeBase = 120f * crouchW + 70f * airW * (1f - proneW);
        float kneeLift = swing * 1.4f;

        Set(8, Quaternion.AngleAxis(-swing * s, swingAxis) * Quaternion.Euler(thighBase, 0f, 0f));
        Set(9, Quaternion.Euler(kneeBase + kneeLift * Mathf.Max(0f, c), 0f, 0f));
        Set(10, Quaternion.AngleAxis(swing * s, swingAxis) * Quaternion.Euler(thighBase, 0f, 0f));
        Set(11, Quaternion.Euler(kneeBase + kneeLift * Mathf.Max(0f, -c), 0f, 0f));

        // ---- arms: holding a gun in front, or reaching ahead when prone
        Quaternion leftHold = Quaternion.Euler(0f, 35f, 70f);
        Quaternion rightHold = Quaternion.Euler(0f, -30f, -70f);
        Quaternion leftProne = Quaternion.Euler(0f, 0f, -80f);
        Quaternion rightProne = Quaternion.Euler(0f, 0f, 80f);

        Quaternion rightUpper = Quaternion.Slerp(rightHold, rightProne, proneW);

        // A cast throws the right arm up and back down: half a sine over 0.6 s.
        float gesture = Mathf.Sin(gestureT * Mathf.PI);
        rightUpper = Quaternion.Slerp(rightUpper, Quaternion.Euler(0f, 0f, 80f), gesture * (1f - proneW));

        Set(4, Quaternion.Slerp(leftHold, leftProne, proneW));
        Set(5, Quaternion.Euler(0f, Mathf.Lerp(95f, 30f, proneW), 0f));
        Set(6, rightUpper);
        Set(7, Quaternion.Euler(0f, Mathf.Lerp(-80f, -30f, proneW) * (1f - gesture), 0f));
    }

    private void Set(int index, Quaternion delta)
    {
        Transform bone = bones[index];
        if (bone != null)
            bone.localRotation = restRotations[index] * delta;
    }
}
