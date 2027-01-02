using System.Collections.Generic;
using System.Text;
using UnityEngine;

/*
 * Drives a humanoid body's Animator from what the body is already doing.
 *
 * Presentation only. It asks an ICharacterBody beside it what the body is
 * doing and decides nothing: no gameplay system reads anything back from here.
 * That is what lets the same component run on both bodies. It stays in
 * Update() rather than moving to Render() over the wire, because it is not a
 * NetworkBehaviour at all: Update runs every frame on every machine for every
 * body, which is exactly when a pose is wanted, and never inside
 * FixedUpdateNetwork, so nothing it reads can disturb the simulation.
 *
 * On TestArena's body one thing does matter to gameplay, as a side effect: the
 * hitboxes ride on the bones, so the pose this produces is the shape that can
 * be shot. That is why the Animator is set to AlwaysAnimate, below. The
 * networked body deliberately does *not* hang its hitboxes on these bones —
 * see CharacterBuilder.MakeMannequin's fitHitboxes.
 *
 * Two ways to pose the body, picked once in Start:
 *
 *   - Clips. If the Animator's controller has any real clip in it — a Mixamo
 *     download or a Kinect capture dropped into the override controller —
 *     the Animator runs and this feeds it parameters.
 *   - Placeholder. If every slot is still the empty stand-in clip, the
 *     Animator is switched off and PlaceholderPose bends the mannequin's
 *     bones by hand, so the body walks, crouches and lies down before anybody
 *     has downloaded anything. Stand-in, not a substitute: it only knows the
 *     mannequin's own skeleton.
 *
 * The Animator parameters, which the generated controller expects:
 *
 *   MoveX, MoveZ   local planar velocity, m/s (strafe, forward)
 *   Speed          planar speed, m/s
 *   Stance         0 standing, 1 crouched, 2 prone (the Stance enum's order)
 *   Airborne       off the ground for longer than a ramp flicker
 *   VerticalSpeed  m/s, + up
 *   LookPitch      degrees, + down. No state reads it: BodyPosture bends the
 *                  body to the look itself, on top of whatever clip plays
 *   Gesture        trigger, fired once per successful ability cast
 *   GestureKind    0 magic, 1 tech (AbilityKind's order)
 */
public class CharacterAnimator : MonoBehaviour
{
    [Tooltip("The Animator on the model. Its Avatar must be humanoid for Mixamo and Kinect clips to retarget onto it.")]
    [SerializeField]
    private Animator animator;

    [Tooltip("The model's root: the Avatar's root object, with the feet at its origin.")]
    [SerializeField]
    private Transform model;

    /// The body being drawn, found beside this component rather than
    /// serialised: it is PlayerAbilityBody in TestArena and NetAbilityBody
    /// over the wire, and this used to hold a reference to four TestArena
    /// components that a networked body simply does not have. See
    /// ICharacterBody.
    private ICharacterBody body;

    [Tooltip("Optional. Fires the cast gesture when an ability goes off.")]
    [SerializeField]
    private AbilityLoadout abilities;

    [Tooltip("Optional. The hand-posed stand-in, used while no clips are assigned.")]
    [SerializeField]
    private PlaceholderPose placeholder;

    [Tooltip("Where the feet are in the body's local space. The body's pivot is the centre of the standing capsule, 1 m up, and the CharacterController stands its skin width (0.08) off the floor — the same compensation PlayerVisual makes for the capsule.")]
    [SerializeField]
    private float feetY = -1.08f;

    // How fast the clips in each stance actually travel, in m/s. These are
    // the blend positions CharacterBuilder files them under, and both
    // builders write them from its constants -- they are duplicated here
    // rather than read because CharacterBuilder is editor-only and this is
    // not, and a serialised copy is what a prefab keeps anyway.
    //
    // Zero in any of them switches the stride correction off for that
    // stance, which is what an older prefab that predates these fields will
    // deserialise as. That is deliberate: no number is better than a wrong
    // one, and the failure is a body that slides exactly as it did before
    // rather than one whose legs spin.

    [Tooltip("Metres per second the standing WALK clips actually travel. Measure with Tools > UnityPB > Measure Clip Speeds. 0 switches stride correction off for this stance.")]
    [SerializeField]
    private float walkClipSpeed = 1.6f;

    [Tooltip("Metres per second the standing RUN clips actually travel. 0 switches stride correction off for this stance.")]
    [SerializeField]
    private float runClipSpeed = 4.4f;

    [Tooltip("Metres per second the crouched clips actually travel. 0 switches stride correction off for this stance.")]
    [SerializeField]
    private float crouchClipSpeed = 1f;

    [Tooltip("Metres per second the prone crawl clips actually travel. 0 switches stride correction off for this stance.")]
    [SerializeField]
    private float crawlClipSpeed = 1f;

    [Tooltip("How long the body must be off the ground before it counts as airborne. CharacterController.isGrounded flickers on ramps and floor joins; without this the legs would twitch into the fall pose on every one.")]
    [SerializeField]
    private float airborneAfter = 0.12f;

    [Tooltip("Smoothing on the move parameters, so blend trees do not snap.")]
    [SerializeField]
    private float dampTime = 0.1f;

    [Tooltip("Aiming up and down, and leaning into starts, stops and turns, on top of whatever clips are in the slots.")]
    [SerializeField]
    private BodyPosture posture = new BodyPosture();

    private Vector3 planarVelocity;

    private static readonly int MoveXId = Animator.StringToHash("MoveX");
    private static readonly int MoveZId = Animator.StringToHash("MoveZ");
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int StanceId = Animator.StringToHash("Stance");
    private static readonly int AirborneId = Animator.StringToHash("Airborne");
    private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
    private static readonly int LookPitchId = Animator.StringToHash("LookPitch");
    private static readonly int GestureId = Animator.StringToHash("Gesture");
    private static readonly int GestureKindId = Animator.StringToHash("GestureKind");
    private static readonly int StrideId = Animator.StringToHash("Stride");

    // Reused every frame. GetCurrentAnimatorClipInfo has an array overload
    // that allocates one per call, which on a body that reports every frame
    // is a garbage collection nobody asked for, on a platform where that
    // matters.
    private readonly List<AnimatorClipInfo> playing = new List<AnimatorClipInfo>();
    private readonly StringBuilder clipLine = new StringBuilder();

    private WeaponSlots weapons;
    private RuntimeAnimatorController defaultClips;
    private AnimatorStateInfo[] layerStates = new AnimatorStateInfo[0];

    private float ungroundedFor;
    private int seenActivations;

    /// True when real clips are driving the body, false when the placeholder is.
    public bool UsingClips { get; private set; }

    // Read by PlaceholderPose, which runs in LateUpdate after this.
    public Vector3 LocalVelocity { get; private set; }
    public Stance CurrentStance { get; private set; }
    public bool Airborne { get; private set; }
    public float LookPitch { get; private set; }

    /// Counts up once per cast; PlaceholderPose plays its own gesture off it.
    public int Gestures { get; private set; }
    public AbilityKind LastGestureKind { get; private set; }

    private void Awake()
    {
        // In the parent, because the net body hangs its weapons off the root
        // and the animator off the visual beneath it.
        weapons = GetComponentInParent<WeaponSlots>();

        body = GetComponent<ICharacterBody>();
        if (body == null)
            Debug.LogError($"{name}: CharacterAnimator has no ICharacterBody beside it, so the model cannot be posed.", this);
    }

    private void Start()
    {
        UsingClips = HasRealClips(animator);

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = UsingClips;
        }

        if (placeholder != null)
            placeholder.enabled = !UsingClips;

        // The placeholder bends its own chest to the look, so without clips
        // this only leans.
        posture.Bind(model, UsingClips ? animator : null);

        if (UsingClips)
            WarnAboutEmptySlots();

        if (abilities != null)
            seenActivations = abilities.Activations;

        // Whatever the builder put on the Animator is the body's own set, and
        // the one to come back to when nothing special is held.
        if (animator != null)
            defaultClips = animator.runtimeAnimatorController;

        if (weapons != null)
            weapons.Changed += ApplyWeaponClips;

        ApplyWeaponClips();
    }

    private void OnDestroy()
    {
        if (weapons != null)
            weapons.Changed -= ApplyWeaponClips;
    }

    /// Wears the held weapon's locomotion set, or the body's own.
    ///
    /// A great sword is a whole-body stance rather than an arm pose, so it
    /// cannot be a masked layer over the gun's walk -- the legs are wider and
    /// the lean is different. The weapon names a whole set instead, and a
    /// third weapon with a stance of its own costs an asset and no code here.
    ///
    /// **Each set has a controller of its own, and that is not duplication.**
    /// A blend tree child's playback RATE lives in the controller, not in the
    /// override set that wraps it -- so two sets sharing one controller play
    /// every clip at the same rate whatever clips are in them, and the sword
    /// walk travels 0.96 m/s against the gun walk's 1.60. Sharing would have
    /// left a swordsman's legs cycling at 60% of the ground he covers. The two
    /// are generated from one method, so the states, the transitions and the
    /// parameters are identical and the swap still preserves the pose.
    private void ApplyWeaponClips()
    {
        if (animator == null || !UsingClips)
            return;

        RuntimeAnimatorController wanted = defaultClips;
        WeaponData held = weapons != null ? weapons.Current : null;
        if (held != null && held.AnimationSet != null)
            wanted = held.AnimationSet;

        if (wanted == null || ReferenceEquals(animator.runtimeAnimatorController, wanted))
            return;

        // Assigning a controller restarts every layer at its default state,
        // so a body swapping weapons mid-stride would snap to the idle for a
        // frame. Where each layer was is read first and played back after.
        int layers = animator.layerCount;
        if (layerStates.Length < layers)
            layerStates = new AnimatorStateInfo[layers];

        for (int i = 0; i < layers; i++)
            layerStates[i] = animator.GetCurrentAnimatorStateInfo(i);

        animator.runtimeAnimatorController = wanted;

        for (int i = 0; i < layers && i < animator.layerCount; i++)
            animator.Play(layerStates[i].fullPathHash, i, layerStates[i].normalizedTime % 1f);

        // The parameters go back to their defaults with the controller and
        // are rewritten in full by the next Update, which is the frame after
        // at worst. Nothing reads them in between.
    }

    /// Says which slots are still empty once the Animator has taken over.
    ///
    /// Filling clips is all or nothing: ONE real clip anywhere switches
    /// PlaceholderPose off for the whole body, and every slot still empty
    /// then plays Unity's default humanoid pose -- a half-crouch with the
    /// arms out. Offline the hitboxes ride those bones, so an unfilled slot
    /// is a different shape to shoot at as well as an ugly one.
    ///
    /// Until now that happened in silence. Four clips out of twenty-one is
    /// indistinguishable, from the outside, from a body that is simply
    /// broken -- and the worst case by far is an empty Stand_Idle, because
    /// that is the controller's default state, so a body standing still
    /// shows the default pose however many other slots are filled. It reads
    /// as "the clips did nothing", which is the opposite of what happened.
    ///
    /// A warning rather than an error: a partly filled controller is a
    /// legitimate state to be in while filling it, and this is exactly the
    /// moment somebody wants to test what they have got so far.
    private void WarnAboutEmptySlots()
    {
        if (animator == null)
            return;

        // Only an override controller has named slots to report. A plain
        // controller that reached here was authored with real clips in it,
        // and has no empty slots to be wrong about.
        AnimatorOverrideController overrides =
            animator.runtimeAnimatorController as AnimatorOverrideController;
        if (overrides == null)
            return;

        List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrides.GetOverrides(pairs);

        List<string> empty = new List<string>();
        HashSet<AnimationClip> distinct = new HashSet<AnimationClip>();
        int shared = 0;

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
        {
            if (pair.Key == null)
                continue;

            // Unassigned, or assigned the slot's own empty stand-in, which
            // is the same thing with more steps. The key's name is the
            // slot's name: the controller keys its slots by the stand-ins.
            if (pair.Value == null || pair.Value.empty)
            {
                empty.Add(pair.Key.name);
                continue;
            }

            // A clip in more than one slot is a borrowed clip. Counting slots
            // alone overstates how done this is, badly: twelve of nineteen
            // filled slots can be four clips wearing other slots' names, and
            // "19 of 21" then reads as nearly finished when the body is
            // actually playing a forward walk in all four directions.
            if (!distinct.Add(pair.Value))
                shared++;
        }

        if (empty.Count == 0 && shared == 0)
            return;

        int filled = pairs.Count - empty.Count;
        string worst = empty.Contains(IdleSlot)
            ? " " + IdleSlot + " is one of them, and that is the controller's "
                + "default state -- a body standing still will show the default "
                + "pose whatever else is filled in."
            : string.Empty;

        StringBuilder note = new StringBuilder();
        note.Append($"{name}: the Animator is driving this body from {filled} of ");
        note.Append($"{pairs.Count} clip slots, {distinct.Count} of them distinct clips.");

        if (empty.Count > 0)
        {
            note.Append($" The {empty.Count} still empty play Unity's default humanoid ");
            note.Append("pose, a half-crouch with the arms out.");
            note.Append(worst);
            note.Append(" Empty: " + string.Join(", ", empty) + ".");
        }

        if (shared > 0)
        {
            note.Append($" {shared} slots hold a clip that is also in another slot, so they ");
            note.Append("are borrowed rather than filled -- the body plays one direction's ");
            note.Append("animation while moving in another, which is what reads as always ");
            note.Append("walking forward. No setting fixes that; only a clip for the ");
            note.Append("direction does.");
        }

        note.Append(" Tools > UnityPB > Check Animation Clips reports the same thing with ");
        note.Append("the import settings.");

        Debug.LogWarning(note.ToString(), this);
    }

    /// The controller's default state. Named here rather than hard-coded in
    /// the message because it is the one slot whose absence is worth calling
    /// out on its own.
    private const string IdleSlot = "Stand_Idle";

    /// Whether the controller has anything in it but the empty stand-ins.
    /// An override controller reports its overrides here, so filling in even
    /// one slot of it counts.
    public static bool HasRealClips(Animator target)
    {
        if (target == null || target.runtimeAnimatorController == null || target.avatar == null)
            return false;

        AnimationClip[] clips = target.runtimeAnimatorController.animationClips;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null && !clips[i].empty)
                return true;

        return false;
    }

    private void Update()
    {
        Vector3 world = body != null ? body.Velocity : Vector3.zero;
        world.y = 0f;
        planarVelocity = world;
        LocalVelocity = transform.InverseTransformDirection(world);
        CurrentStance = body != null ? body.Stance : Stance.Standing;
        LookPitch = body != null ? body.LookPitch : 0f;

        bool grounded = body == null || body.IsGrounded;
        ungroundedFor = grounded ? 0f : ungroundedFor + Time.deltaTime;
        float vertical = body != null ? body.VerticalVelocity : 0f;

        // A jump is airborne from its first frame, or the take-off would wait
        // out the flicker filter and look late.
        Airborne = ungroundedFor > airborneAfter || (!grounded && vertical > 1f);

        if (abilities != null && abilities.Activations != seenActivations)
        {
            seenActivations = abilities.Activations;
            LastGestureKind = abilities.LastActivatedKind;
            Gestures++;

            if (UsingClips && animator.isActiveAndEnabled)
            {
                animator.SetInteger(GestureKindId, (int)LastGestureKind);
                animator.SetTrigger(GestureId);
            }
        }

        if (!UsingClips || animator == null || !animator.isActiveAndEnabled)
            return;

        float dt = Time.deltaTime;
        animator.SetFloat(MoveXId, LocalVelocity.x, dampTime, dt);
        animator.SetFloat(MoveZId, LocalVelocity.z, dampTime, dt);
        animator.SetFloat(SpeedId, LocalVelocity.magnitude, dampTime, dt);
        animator.SetInteger(StanceId, (int)CurrentStance);
        animator.SetBool(AirborneId, Airborne);
        animator.SetFloat(VerticalSpeedId, vertical);
        animator.SetFloat(LookPitchId, LookPitch);
        animator.SetFloat(StrideId, Stride(LocalVelocity.magnitude));

        ReportToHud();
    }

    /// Says which clip is actually on screen, and how fast it is being made
    /// to play.
    ///
    /// Everything about a blend tree is invisible from the outside. Twelve
    /// slots held a forward clip for two days and the only symptom was "it
    /// always moves forward"; a 45 degree diagonal in a Left slot reads as
    /// "left is a bit off"; a clip played at 2.9x reads as "right is wrong"
    /// -- three different causes, all describable only as a feeling. The
    /// Animator knows the answer to all three and was never asked.
    ///
    /// GetCurrentAnimatorClipInfo returns the children of the tree that are
    /// blended right now and their weights, so this is the ground truth
    /// about what is being watched, not a restatement of what was filed.
    /// The List overload is the one that does not allocate every frame.
    private void ReportToHud()
    {
        DebugHud.Set(name, "move",
            $"x {LocalVelocity.x,5:0.00}  z {LocalVelocity.z,5:0.00}  "
            + $"= {LocalVelocity.magnitude,4:0.00} m/s  stride {Stride(LocalVelocity.magnitude):0.00}x");

        animator.GetCurrentAnimatorClipInfo(0, playing);
        if (playing.Count == 0)
        {
            DebugHud.Set(name, "clip", "(nothing)");
            return;
        }

        // The two heaviest, because a directional tree blends three or four
        // and the tail of that is never what anybody is looking at.
        int first = 0, second = -1;
        for (int i = 1; i < playing.Count; i++)
            if (playing[i].weight > playing[first].weight)
                first = i;
        for (int i = 0; i < playing.Count; i++)
            if (i != first && (second < 0 || playing[i].weight > playing[second].weight))
                second = i;

        clipLine.Length = 0;
        Append(clipLine, playing[first]);
        if (second >= 0 && playing[second].weight > 0.01f)
        {
            clipLine.Append("  +  ");
            Append(clipLine, playing[second]);
        }

        DebugHud.Set(name, "clip", clipLine.ToString());
    }

    private static void Append(StringBuilder into, AnimatorClipInfo info)
    {
        into.Append(info.clip == null ? "(empty)" : info.clip.name);
        into.Append(' ');
        into.Append(Mathf.RoundToInt(info.weight * 100f));
        into.Append('%');
    }

    /// How much faster than normal the locomotion clips have to play for the
    /// feet to keep up with the ground.
    ///
    /// The blend tree files each clip under its own travel speed, so between
    /// the slowest and fastest clip of a stance the tree is already playing
    /// something that moves at about the right rate and this is 1. Outside
    /// that range there is no clip to blend to and the only lever left is
    /// the playback rate: the body does 5 m/s and the fastest clip here
    /// travels 4.4, so a sprint is 1.14x.
    ///
    /// Crouch is the case that makes this necessary rather than tidy. A
    /// crouch sneak travels about 1 m/s and the body crouch-walks at 3, so
    /// without this the feet skate over two thirds of the distance covered.
    /// With it the legs cycle three times too fast, which looks hurried and
    /// is at least attached to the floor. The real fix is a crouch-walk clip
    /// that moves at a crouch-walk speed, or a slower crouch -- and the
    /// second is a gameplay change, so it is Chris's and not this file's.
    private float Stride(float speed)
    {
        float slowest, fastest;

        switch (CurrentStance)
        {
            case Stance.Crouched:
                slowest = fastest = crouchClipSpeed;
                break;
            case Stance.Prone:
                slowest = fastest = crawlClipSpeed;
                break;
            default:
                slowest = walkClipSpeed;
                fastest = runClipSpeed;
                break;
        }

        // A stance whose speeds were never written is a stance this should
        // not touch. Returning 1 leaves the Animator exactly as it was.
        if (slowest <= 0.01f || fastest <= 0.01f)
            return 1f;

        // Standing still is the idle clip at full weight, and an idle has no
        // stride to match. Scaling it would make a body breathe faster for
        // having run somewhere.
        if (speed <= 0.01f)
            return 1f;

        return speed / Mathf.Clamp(speed, slowest, fastest);
    }

    private void LateUpdate()
    {
        if (model == null)
            return;

        // Feet on the floor, and along with the collider when cover leans it
        // sideways, so what is drawn stays where the capsule is. The same job
        // PlayerVisual does for the capsule body.
        Vector3 lean = body != null ? body.LeanOffset : Vector3.zero;
        model.localPosition = new Vector3(lean.x, feetY, lean.z);

        // After the Animator has written the pose, which is why it is here
        // and not in Update.
        WeaponData held = weapons != null ? weapons.Current : null;
        posture.Apply(
            transform,
            planarVelocity,
            LookPitch,
            CurrentStance == Stance.Prone,
            held == null || !held.IsMelee,
            Time.deltaTime);
    }
}
