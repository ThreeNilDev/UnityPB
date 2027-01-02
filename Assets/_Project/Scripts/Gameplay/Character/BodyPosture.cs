using UnityEngine;

/*
 * What a locomotion clip cannot know: where the player is looking, and that
 * the body has weight.
 *
 *   Aim   The spine, head and arms follow the look pitch, so everybody else
 *         can see where a body is aiming. LookPitch had been handed to the
 *         Animator since the first version and nothing ever read it.
 *   Lean  The whole body tips from the feet into a start, back against a
 *         stop, and into a turn.
 *
 * Added on top of whatever clip is playing rather than authored as clips, so
 * it works with any set that goes into the slots and no set has to carry
 * aim poses of its own. Bones are found by humanoid role and turned about the
 * body's own right axis in world space, never about a bone's local axes,
 * because those differ on every rig.
 *
 * Presentation only, like the component that owns it: nothing in the
 * simulation reads it and nothing goes on the wire. Every machine works it
 * out from the velocity and pitch it already has. The one side effect is the
 * one clips already have: in TestArena the hitboxes ride these bones, so an
 * upper body that bends takes its hitboxes with it. NetworkArena's do not.
 *
 * It changes neither where a shot goes nor the first-person camera. Both hang
 * off the camera pivot, which is not part of the model.
 */
[System.Serializable]
public class BodyPosture
{
    [Header("Aim")]
    [Tooltip("How much of the look pitch the body shows. 0 switches aiming off.")]
    [SerializeField, Range(0f, 1f)]
    private float aimAmount = 1f;

    [Tooltip("How much of that is the spine bending. The head and arms make up the rest from the neck and shoulders, so the gun still points all the way at the target. Much higher and looking at your feet folds the body in half.")]
    [SerializeField, Range(0f, 1f)]
    private float spineShare = 0.6f;

    [Tooltip("How quickly the body catches up with the look, in seconds. Over the wire the pitch arrives in steps; this is what hides them.")]
    [SerializeField]
    private float aimSmoothing = 0.06f;

    [Header("Lean")]
    [Tooltip("Degrees of lean per metre per second of sudden change in velocity. 0 switches leaning off.")]
    [SerializeField]
    private float leanPerSpeed = 2f;

    [Tooltip("The most the body will ever lean, in degrees.")]
    [SerializeField]
    private float maxLean = 9f;

    [Tooltip("How long the body takes to settle into a new velocity, in seconds. Longer holds the lean for longer.")]
    [SerializeField]
    private float settleTime = 0.25f;

    [Tooltip("How quickly the lean itself moves, in seconds, so a sudden start tips the body rather than snapping it.")]
    [SerializeField]
    private float leanSmoothing = 0.08f;

    /// A teleport reads as hundreds of metres a second for one frame on a
    /// body whose velocity is measured from where it went.
    private const float FastestBelievable = 10f;

    private static readonly HumanBodyBones[] SpineRoles =
    {
        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
    };

    private static readonly HumanBodyBones[] ArmRoles =
    {
        HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
    };

    private Transform model;
    private Quaternion modelRest;
    private Bone[] spine = new Bone[0];
    private Bone[] arms = new Bone[0];
    private Bone[] head = new Bone[0];

    private float upright = 1f;
    private float pitch;
    private Vector3 settled;
    private Vector3 lean;

    /// `animator` is null for a body posed by PlaceholderPose, which bends its
    /// own chest. That body still leans.
    public void Bind(Transform modelRoot, Animator animator)
    {
        model = modelRoot;
        modelRest = model != null ? model.localRotation : Quaternion.identity;

        if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            return;

        spine = Find(animator, SpineRoles);
        arms = Find(animator, ArmRoles);
        head = Find(animator, new[] { HumanBodyBones.Head });
    }

    /// Call from LateUpdate, after the Animator has written its pose.
    /// `velocity` is planar and in world space: a body that turns on the spot
    /// has not changed where it is going, and must not lean for it.
    public void Apply(Transform body, Vector3 velocity, float lookPitch, bool prone, bool aimsArms, float dt)
    {
        if (model == null)
            return;

        // Lying down there is no spine to bend upward and no feet to tip over.
        upright = Mathf.MoveTowards(upright, prone ? 0f : 1f, dt / 0.25f);

        Lean(body, velocity, dt);
        Aim(body.right, lookPitch, aimsArms, dt);
    }

    private void Lean(Transform body, Vector3 velocity, float dt)
    {
        velocity = Vector3.ClampMagnitude(velocity, FastestBelievable);

        // How far the body is behind its own feet: `settled` trails the real
        // velocity, so the gap is large just after a change and gone once
        // the pace is steady. Forward on a start, backward on a stop, and
        // inward through a turn all fall out of the one subtraction.
        settled = Vector3.Lerp(settled, velocity, Follow(settleTime, dt));
        Vector3 wanted = Vector3.ClampMagnitude((velocity - settled) * leanPerSpeed, maxLean);
        lean = Vector3.Lerp(lean, wanted, Follow(leanSmoothing, dt));

        Vector3 local = body.InverseTransformDirection(lean) * upright;
        float degrees = local.magnitude;
        model.localRotation = degrees > 0.01f
            ? Quaternion.AngleAxis(degrees, Vector3.Cross(Vector3.up, local)) * modelRest
            : modelRest;
    }

    private void Aim(Vector3 right, float lookPitch, bool aimsArms, float dt)
    {
        pitch = Mathf.Lerp(pitch, lookPitch, Follow(aimSmoothing, dt));

        float total = pitch * aimAmount * upright;
        float fromSpine = spine.Length > 0 ? total * spineShare : 0f;

        // Parents first, so each bone carries what the ones below it did.
        for (int i = 0; i < spine.Length; i++)
            spine[i].Turn(Quaternion.AngleAxis(fromSpine / spine.Length, right));

        Quaternion rest = Quaternion.AngleAxis(total - fromSpine, right);
        for (int i = 0; i < head.Length; i++)
            head[i].Turn(rest);

        // A sword is carried, not pointed, so its arms only go where the
        // spine takes them.
        Quaternion armTurn = aimsArms ? rest : Quaternion.identity;
        for (int i = 0; i < arms.Length; i++)
            arms[i].Turn(armTurn);
    }

    /// The share of a gap to close this frame, the same at any frame rate.
    private static float Follow(float seconds, float dt) =>
        seconds > 0.0001f ? 1f - Mathf.Exp(-dt / seconds) : 1f;

    private static Bone[] Find(Animator animator, HumanBodyBones[] roles)
    {
        // Chest and UpperChest are optional in a humanoid Avatar, so how many
        // there are is a fact about the rig.
        System.Collections.Generic.List<Bone> found = new System.Collections.Generic.List<Bone>();
        foreach (HumanBodyBones role in roles)
        {
            Transform t = animator.GetBoneTransform(role);
            if (t != null)
                found.Add(new Bone(t));
        }
        return found.ToArray();
    }

    /// A bone that is turned on top of the Animator's pose every frame.
    ///
    /// The turn is relative, so it is only right while the Animator rewrites
    /// the bone first. On a frame where it did not, turning again would stack
    /// one turn on the last and wind the spine round. Finding exactly what
    /// was left here last time means nothing wrote it, and the pose from
    /// before that turn is used instead.
    private class Bone
    {
        private readonly Transform bone;
        private Quaternion posed;
        private Quaternion left;
        private bool turned;

        public Bone(Transform bone)
        {
            this.bone = bone;
        }

        public void Turn(Quaternion world)
        {
            // Equals and not ==, which calls two rotations a fraction of a
            // degree apart the same and would freeze a slow idle.
            if (turned && bone.localRotation.Equals(left))
                bone.localRotation = posed;

            posed = bone.localRotation;
            bone.rotation = world * bone.rotation;
            left = bone.localRotation;
            turned = true;
        }
    }
}
