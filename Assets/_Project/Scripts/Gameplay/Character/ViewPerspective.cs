using UnityEngine;

/// Why the camera has pulled back. One slot per reason, so two reasons
/// overlapping (blinking while airborne) hold the camera out until the last
/// of them lets go, rather than the shorter one cutting the longer one short.
public enum PerspectiveReason
{
    /// A teleport went off. You want to watch yourself arrive.
    Blink = 0,

    /// Off the ground. Chris, on why this is worth having: third person "will
    /// be better for jumping around and teleporting".
    Airborne = 1,

    /// Reserved. Shadowrun went third person for the katana; when a melee
    /// weapon lands here it should call Request with this and nothing else
    /// about this component needs to change.
    Melee = 2,
}

/*
 * Where the camera sits: at the eyes, or out behind the shoulder.
 *
 * Modelled on Shadowrun (2007), which is a first-person shooter that drops to
 * third person for particular things -- swinging the katana, and while smoke
 * is up -- rather than offering a camera toggle. The camera moves because of
 * what you are doing, so it is a cue rather than a preference: being outside
 * your own body tells you something is happening.
 *
 * That is the whole design here. There is deliberately no "third person" key.
 * A reason asks for the camera with Request(reason, hold) and the camera goes
 * out; when every reason has let go it comes back. Each reason has its own
 * hold, so overlapping reasons extend rather than truncate each other.
 *
 * Two reasons are detected here rather than pushed in, because both are things
 * this component can already see and neither should have to know a camera
 * exists:
 *
 *   - Airborne, read off ICharacterBody, the same source CharacterAnimator
 *     poses from.
 *   - Blink, read off the loadout's cast counter and the AbilityLook on the
 *     asset that was cast -- exactly how AbilityEffects decides what to draw.
 *     Reading Look rather than the ability's type is what lets a future
 *     ability that also teleports get the camera for free.
 *
 * Presentation only. It writes the camera mount's local position, hides the
 * gun arm's renderers and switches your own body on; nothing in the
 * simulation reads any of it back, and deleting this component leaves a
 * playable first-person game. In particular it does *not* change where shots
 * go: a shot leaves the muzzle, which hangs off the pivot, and the pivot
 * still carries the aim whatever the camera is doing. The crosshair does stop
 * agreeing with the shot while the camera is out -- see the note on distance.
 *
 * It runs on the local body only. Over the wire every proxy carries this
 * component too, and a proxy has no camera to move, so it leaves early rather
 * than sphere-casting once per proxy per frame.
 *
 * Execution order 100 puts it after everything that moves the pivot: PlayerLook
 * lerps the pivot's position offline and NetPlayer writes the pivot's pitch
 * over the wire, both in LateUpdate, and this sphere-casts from the pivot. At
 * the default order it would be a coin toss across GameObjects, and losing it
 * means casting from where the pivot was last frame -- which reads as the
 * camera snagging on walls while you turn.
 */
[DefaultExecutionOrder(100)]
public class ViewPerspective : MonoBehaviour
{
    [Tooltip("Pitches with the view. The camera orbits this, so looking down lifts the camera up and behind.")]
    [SerializeField, Required]
    private Transform cameraPivot;

    [Tooltip("The camera's own transform, a child of the pivot. This is what moves; the pivot is left to PlayerLook and NetPlayer.")]
    [SerializeField, Required]
    private Transform cameraMount;

    [Tooltip("Used only to tell the local body from a proxy: a proxy's camera is disabled, and a proxy has no camera to move.")]
    [SerializeField]
    private Camera view;

    [Tooltip("Optional. The cast counter this watches for a Blink. Without it the camera never pulls back for a teleport.")]
    [SerializeField]
    private AbilityLoadout loadout;

    [Tooltip("Optional. What the body is holding, which is what decides the Melee reason. Without it the camera never pulls back for a katana. Found beside this component if left empty, because both bodies carry one.")]
    [SerializeField]
    private WeaponSlots weapons;

    [Tooltip("Optional. Its renderers are switched off while the camera is out, because a viewmodel hanging in mid-air beside you is worse than no gun at all. The object stays active: the muzzle under it is where shots come from.")]
    [SerializeField]
    private Transform gunArm;

    [Tooltip("Optional. The casting hand, hidden with the gun arm for the same reason: it belongs to the first-person view and has no business floating beside a third-person body. ViewCastHand owns whether it is active at all; this only owns whether its renderers are allowed to draw.")]
    [SerializeField]
    private Transform castHand;

    [Tooltip("Your own body's renderer root, switched from shadows-only to visible once the camera is far enough out to see it from outside. Needed on both bodies: TestArena builds the local mannequin shadows-only so you are not inside your own head, and NetPlayer switches yours off entirely at spawn for the same reason -- so without this, third person shows an empty shadow or nothing at all.")]
    [SerializeField]
    private GameObject ownBody;

    [Header("Shape")]
    [Tooltip("How far behind the eyes the camera sits, in metres. Kept short on purpose: the crosshair is drawn at screen centre and a shot leaves the muzzle, so the further back this goes the further the two disagree at close range.")]
    [SerializeField]
    private float distance = 2.6f;

    [Tooltip("How far to the side, in metres. Over the shooting shoulder, so the body does not sit on top of what you are aiming at.")]
    [SerializeField]
    private float shoulder = 0.5f;

    [Tooltip("How far up, in metres. Lifts the view clear of the head.")]
    [SerializeField]
    private float height = 0.15f;

    [Tooltip("Radius of the cast that keeps the camera out of walls. Wider than it looks necessary, because the near clip plane is only 0.05 and a camera that stops exactly on a surface still sees through it at the corners.")]
    [SerializeField]
    private float clearance = 0.25f;

    [Tooltip("What the camera will not pass through. Default layer only: it must not collide with bodies or hitboxes, or standing near someone would shove the camera into your own head.")]
    [SerializeField]
    private LayerMask blockers = 1 << 0;

    [Header("Timing")]
    [Tooltip("Seconds for the camera to swing out. Quick: this is reacting to something that already happened.")]
    [SerializeField]
    private float pullOut = 0.07f;

    [Tooltip("Seconds for the camera to come back. Slower than going out, so the return settles instead of snapping and you get a moment to see where you landed.")]
    [SerializeField]
    private float pullIn = 0.3f;

    [Header("Reasons")]
    [Tooltip("Whether a teleport pulls the camera back. Off since 2026-12-29. Chris, after going back to the original: \"it only looks like that with the sword, when first person it does a hand animation\" -- Shadowrun drops to third person for the katana, and a cast in first person stays in first person and throws the off hand out instead. See ViewCastHand, which is what a blink does now. Everything below it still works if this is switched back on.")]
    [SerializeField]
    private bool onBlink = false;

    [Tooltip("How long the camera stays out after a teleport, in seconds. Short on purpose: the whole of what there is to see is the dissolve and the arrival, and both are over inside a third of a second. Chris, after watching it: \"maybe it spends too long in third person ... when you are just going forward it seems too long\".")]
    [SerializeField]
    private float blinkHold = 0.4f;

    [Tooltip("How far out the camera jumps the instant a teleport lands, as a fraction of the full distance, before easing the rest of the way. 1 is all the way, which is what \"pretty instant\" means: at anything less the body is still fading in as the camera arrives, so the dissolve plays against the inside of your own head and the only thing you actually see is the body afterwards. Smoothing alone cannot be quick enough here -- see the note in Detect.")]
    [SerializeField, Range(0f, 1f)]
    private float blinkSnap = 1f;

    [Tooltip("Whether being in the air pulls the camera back. Off since 2026-12-29, which leaves the katana as the only reason there will be. Chris: \"i only want third person to be when you have a katana, as jumping with it is weird when youre in first person\". It is the same correction the blink took a few hours earlier -- Shadowrun drops to third person for what you are HOLDING, not for what you are doing -- and the machinery below is untouched either time.")]
    [SerializeField]
    private bool onAirborne = false;

    [Tooltip("How long off the ground before the camera pulls back, in seconds. Longer than CharacterAnimator's own flicker filter: a leg twitching on a ramp seam is a detail, the whole camera moving on one is motion sickness.")]
    [SerializeField]
    private float airborneAfter = 0.22f;

    [Tooltip("How long the camera stays out after landing, in seconds. Enough to see the landing rather than cutting to first person at the moment of impact.")]
    [SerializeField]
    private float airborneHold = 0.35f;

    [Tooltip("Whether holding a melee weapon pulls the camera back. This is Shadowrun's actual rule and, since the blink and the jump both gave theirs up, the only reason left switched on. Which weapons count is not decided here: WeaponData.thirdPerson says so per weapon, and this is the master switch over all of them.")]
    [SerializeField]
    private bool onMelee = true;

    [Tooltip("How long the camera stays out after the katana goes away, in seconds. Short, because unlike a jump or a blink this reason ends on a decision rather than on an event -- the hold is only here so that the state can be re-requested every frame instead of being remembered.")]
    [SerializeField]
    private float meleeHold = 0.12f;

    [Header("Your own body")]
    [Tooltip("How far out the camera must be before your own body appears, in metres. Not zero: between the eyes and here the camera is inside the head, and switching the body on there shows the inside of a skull.")]
    [SerializeField]
    private float bodyShowsAt = 1f;

    [Tooltip("How far back in it must come before the body goes again. Lower than bodyShowsAt on purpose -- one threshold would flicker for a camera sitting on it.")]
    [SerializeField]
    private float bodyHidesAt = 0.8f;

    private ICharacterBody body;

    /// Step bob, the landing dip and the strafe roll. Optional: without one
    /// the camera is simply still. Found beside this component and driven from
    /// here rather than running itself, so there is no question which of the
    /// two gets the frame's velocity first.
    private ViewMotion motion;

    private readonly float[] holds = new float[3];
    private float ungroundedFor;
    private float current;
    private float currentRate;

    /// Where the camera ended up, after the sphere cast. See Distance.
    private float applied;
    private int seenCasts;
    private Renderer[] gunArmRenderers;
    private bool gunArmHidden;
    private Renderer[] ownBodyRenderers;

    /// Null until the body has been put into its resting state once. That
    /// matters over the wire: NetPlayer.Spawned switches your own body off,
    /// and whether that happens before or after this component's first frame
    /// is not something either of them can promise. Starting undecided means
    /// the first pass always applies, whichever way round they ran.
    private bool? bodyShown;

    /// How far out the camera actually is, in metres, after walls have had
    /// their say. 0 is first person. Deliberately the applied distance and not
    /// the wanted one: with your back to a wall the camera wants 2.6 m and
    /// gets none of it, and anything asking this is asking what the player can
    /// see, not what was intended.
    public float Distance => applied;

    /// True once the camera is far enough out that the view is really third
    /// person -- the body is drawn and the gun arm is not.
    public bool IsThirdPerson => applied > bodyHidesAt;

    /// Whether a reason is switched on at all. Checked in Request rather than
    /// at each detection site, so turning one off also silences callers
    /// outside this file -- a melee weapon asking for the camera every frame
    /// of a swing does not need to know whether Chris has the setting on.
    public bool Enabled(PerspectiveReason reason) => reason switch
    {
        PerspectiveReason.Blink => onBlink,
        PerspectiveReason.Airborne => onAirborne,
        PerspectiveReason.Melee => onMelee,
        _ => false,
    };

    /// Ask for the camera. The longest outstanding hold for a reason wins, so
    /// a caller asking repeatedly -- every frame a katana is swinging, say --
    /// just keeps it out, and one asking once gets exactly the hold it asked
    /// for. Safe to call on a proxy: it is ignored there along with everything
    /// else.
    public void Request(PerspectiveReason reason, float hold)
    {
        int i = (int)reason;
        if (i < 0 || i >= holds.Length || !Enabled(reason))
            return;

        holds[i] = Mathf.Max(holds[i], hold);
    }

    /// Drop a reason now rather than waiting its hold out. For something that
    /// ends on an event instead of on a clock.
    public void Release(PerspectiveReason reason)
    {
        int i = (int)reason;
        if (i >= 0 && i < holds.Length)
            holds[i] = 0f;
    }

    private void Awake()
    {
        body = GetComponent<ICharacterBody>();
        motion = GetComponent<ViewMotion>();

        // Both bodies carry one, so finding it is better than two
        // builders remembering to wire it.
        if (weapons == null)
            weapons = GetComponent<WeaponSlots>();

        // Both collected with includeInactive, because over the wire your own
        // body may already be switched off by the time this runs.
        gunArmRenderers = FirstPersonRenderers();

        if (ownBody != null)
            ownBodyRenderers = ownBody.GetComponentsInChildren<Renderer>(true);
    }

    private void Start()
    {
        if (loadout != null)
            seenCasts = loadout.Activations;

        // Start at the eyes, whatever the mount was left at in the prefab.
        current = 0f;
        if (cameraMount != null)
            cameraMount.localPosition = Vector3.zero;
    }

    private void OnDisable()
    {
        // Hand everything back as found. Otherwise a body switched off
        // mid-blink comes back with no gun arm and, if it was mid-reveal, with
        // a solid copy of itself filling the screen.
        //
        // Only the renderers are put back, not the body's active state: this
        // also runs when a body is switched off on elimination or despawn, and
        // activating it on the way out so that it could cast a shadow would be
        // this component overruling NetPlayer about whether the body is there
        // at all. Set bodyShown undecided so the next enable applies afresh.
        ShowGunArm();
        RestOwnBodyRenderers();
        bodyShown = null;

        current = 0f;
        currentRate = 0f;
        applied = 0f;
        for (int i = 0; i < holds.Length; i++)
            holds[i] = 0f;

        if (motion != null)
            motion.Rest();

        if (cameraMount != null)
        {
            cameraMount.localPosition = Vector3.zero;
            cameraMount.localRotation = Quaternion.identity;
        }
    }

    private void LateUpdate()
    {
        // A proxy has no camera of its own, so there is nothing here to do and
        // no reason to pay for a sphere cast per body per frame.
        if (cameraPivot == null || cameraMount == null)
            return;

        // Somebody else's body -- but put the first-person view away on the
        // way out rather than only leaving. Over the wire the gun arm and the
        // casting hand are on the prefab, so they are on every body in the
        // session, and a proxy that is never ticked keeps whatever the prefab
        // was saved with: a gun cube and a hand floating out of a stranger's
        // head, seen by everyone. ViewCastHand deactivates its own root for
        // the same reason and the two compose, this owning `enabled` and that
        // owning whether the object is there at all.
        //
        // It costs one pass and then nothing: HideGunArm is guarded by its own
        // flag, so every later frame is a bool test.
        if (view != null && !view.enabled)
        {
            HideGunArm();
            return;
        }

        float dt = Time.deltaTime;

        // Bob and roll, scaled down as the camera leaves the head. Fed last
        // frame's distance rather than this one's, because this frame's is not
        // known until Apply below has asked the walls -- and one frame of lag
        // on how strongly the bob is scaled is not something an eye can find.
        if (motion != null)
            motion.Tick(dt, distance > 0.0001f ? applied / distance : 0f);

        Detect(dt);

        bool wanted = false;
        for (int i = 0; i < holds.Length; i++)
        {
            if (holds[i] <= 0f)
                continue;

            holds[i] = Mathf.Max(0f, holds[i] - dt);
            wanted = true;
        }

        // Where the camera would like to be, before walls get a say.
        float target = wanted ? distance : 0f;
        float smooth = target > current ? pullOut : pullIn;
        current = Mathf.SmoothDamp(current, target, ref currentRate, smooth, Mathf.Infinity, dt);
        if (current < 0.002f)
            current = 0f;

        Apply(current);
    }

    /// The two reasons this component can see for itself.
    private void Detect(float dt)
    {
        // What you are holding. A state rather than an event, so it is asked
        // again every frame and never remembered: putting the katana away
        // brings the camera in because the hold runs out, with nothing to
        // switch off and nothing that can get stuck on. Same shape as the
        // airborne reason below.
        //
        // The weapon decides, not this component -- WeaponData.thirdPerson.
        // A second melee weapon then costs an asset and no code, which is the
        // same bargain AbilityLook strikes for what a cast looks like.
        if (weapons != null && weapons.WantsThirdPerson)
            Request(PerspectiveReason.Melee, meleeHold);

        bool grounded = body == null || body.IsGrounded;
        ungroundedFor = grounded ? 0f : ungroundedFor + dt;
        if (ungroundedFor > airborneAfter)
            Request(PerspectiveReason.Airborne, airborneHold);

        if (loadout == null)
            return;

        int casts = loadout.Activations;
        if (casts == seenCasts)
            return;

        seenCasts = casts;

        AbilityData cast = loadout.Slot(loadout.LastActivatedSlot);
        if (cast == null || cast.Look != AbilityLook.Blink)
            return;

        Request(PerspectiveReason.Blink, blinkHold);

        // Jump most of the way out at once, then ease the rest.
        //
        // Smoothing alone cannot be quick enough for this one, and shortening
        // pullOut until it is would make the jump reason snap too. The reason
        // is that a blink has no run-up: a teleport happens between two ticks,
        // and nothing knows a cast occurred until the body is already at the
        // far end, so there is no warning to start moving the camera on. By
        // the time a smooth pull-out arrives the thing it was meant to show
        // has finished -- the streak fades in 0.35 s.
        //
        // Jumping outright would be worse than late, so this takes most of the
        // distance immediately and eases the last of it, which reads as the
        // camera being knocked back by the teleport rather than as a cut.
        //
        // Only ever outward: Max, so a camera already further out for a jump
        // is not dragged in by a blink.
        if (Enabled(PerspectiveReason.Blink))
        {
            current = Mathf.Max(current, distance * blinkSnap);
            currentRate = 0f;
        }
    }

    /// Put the camera at a distance, stopping it short of anything solid.
    private void Apply(float wanted)
    {
        if (wanted <= 0f)
        {
            applied = 0f;
            Place(Vector3.zero);
            ShowGunArm();
            SetOwnBody(false);
            return;
        }

        // Cast along the line the camera travels rather than straight back, so
        // the shoulder and height offsets are tested too: at full distance the
        // camera is up and to the side, and a cast straight back would happily
        // report clear air while the camera itself is inside a pillar.
        Vector3 origin = cameraPivot.position;
        Vector3 full = cameraPivot.TransformVector(Offset(wanted));
        float length = full.magnitude;
        float allowed = wanted;

        if (length > 0.0001f)
        {
            Vector3 direction = full / length;
            if (Physics.SphereCast(
                    origin,
                    clearance,
                    direction,
                    out RaycastHit hit,
                    length,
                    blockers,
                    QueryTriggerInteraction.Ignore))
            {
                // Scale the whole offset back by however much of the line was
                // clear, so the camera slides in along the same path instead
                // of jumping to a different one.
                allowed = wanted * Mathf.Clamp01(hit.distance / length);
            }
        }

        applied = allowed;
        Place(Offset(allowed));

        if (allowed > 0.05f)
            HideGunArm();
        else
            ShowGunArm();

        // Hysteresis: out past bodyShowsAt it appears, back inside bodyHidesAt
        // it goes. Between the two it stays as it was. Written against true
        // and false rather than with ! because bodyShown starts undecided --
        // "not shown" has to cover "never set yet", so the first frame puts
        // the body into its resting state whichever way it was left.
        if (bodyShown != true && allowed >= bodyShowsAt)
            SetOwnBody(true);
        else if (bodyShown != false && allowed <= bodyHidesAt)
            SetOwnBody(false);
    }

    /// Put the camera where the boom says, plus whatever the body's motion is
    /// adding, plus the roll.
    ///
    /// The bob arrives in the *body's* space and is converted into the pivot's,
    /// which is not pedantry: the pivot is pitched, so its local Y points along
    /// the view. Added raw, a vertical bob would become a forward-and-back
    /// lurch as soon as you looked down -- strongest at 80 degrees, where the
    /// pivot's up is nearly the world's forward. Through the body it is up and
    /// down whatever you are looking at.
    ///
    /// The roll is a local Z, which is the view's own forward axis, so it
    /// rolls the horizon rather than swinging the camera sideways. Nothing
    /// else writes the mount's rotation.
    private void Place(Vector3 boom)
    {
        Vector3 bob = Vector3.zero;
        float roll = 0f;

        if (motion != null)
        {
            bob = cameraPivot.InverseTransformVector(transform.TransformVector(motion.Offset));
            roll = motion.Roll;
        }

        cameraMount.localPosition = boom + bob;
        cameraMount.localRotation = Mathf.Abs(roll) > 0.0001f
            ? Quaternion.Euler(0f, 0f, roll)
            : Quaternion.identity;
    }

    /// The camera's place at a given distance back, in the pivot's space. The
    /// side and lift scale with the distance so that the camera leaves the
    /// eyes travelling straight back and arrives over the shoulder, rather
    /// than sliding sideways out of your own head on the first frame.
    private Vector3 Offset(float back)
    {
        float t = distance > 0.0001f ? back / distance : 0f;
        return new Vector3(shoulder * t, height * t, -back);
    }

    /// Everything that belongs to the first-person view and must not draw
    /// once the camera is behind you: the gun arm, and the casting hand.
    ///
    /// Gathered with includeInactive, because the hand spends almost all of
    /// its life deactivated -- missing it would leave it drawing in third
    /// person on the one cast that happened to be airborne.
    private Renderer[] FirstPersonRenderers()
    {
        Renderer[] arm = gunArm != null
            ? gunArm.GetComponentsInChildren<Renderer>(true)
            : System.Array.Empty<Renderer>();

        Renderer[] cast = castHand != null
            ? castHand.GetComponentsInChildren<Renderer>(true)
            : System.Array.Empty<Renderer>();

        if (cast.Length == 0)
            return arm;

        if (arm.Length == 0)
            return cast;

        var all = new Renderer[arm.Length + cast.Length];
        arm.CopyTo(all, 0);
        cast.CopyTo(all, arm.Length);
        return all;
    }
    private void HideGunArm()
    {
        if (gunArmHidden || gunArmRenderers == null)
            return;

        for (int i = 0; i < gunArmRenderers.Length; i++)
            if (gunArmRenderers[i] != null)
                gunArmRenderers[i].enabled = false;

        gunArmHidden = true;
    }

    private void ShowGunArm()
    {
        if (!gunArmHidden || gunArmRenderers == null)
            return;

        for (int i = 0; i < gunArmRenderers.Length; i++)
            if (gunArmRenderers[i] != null)
                gunArmRenderers[i].enabled = true;

        gunArmHidden = false;
    }

    /// Your own body, visible or not.
    ///
    /// Done with shadowCastingMode rather than SetActive, because that is what
    /// TestArena already does to keep you from looking out through the inside
    /// of your own head: CharacterBuilder.MakeMannequin's firstPerson flag
    /// sets every renderer to ShadowsOnly. Flipping the same switch is all
    /// third person needs there, and it gives the networked body the same
    /// resting state instead of a second mechanism that happens to look the
    /// same.
    ///
    /// The side effect is deliberate and worth having: at rest your own body
    /// is present and casting a shadow rather than absent. Over the wire it
    /// used to be switched off outright, so you had no shadow at all -- which
    /// is one of the cheapest cues a first-person game has for where you are
    /// standing.
    private void SetOwnBody(bool show)
    {
        if (ownBody == null || bodyShown == show)
            return;

        bodyShown = show;

        // Deliberately never SetActive. Whether a body is in play at all
        // belongs to one owner per body -- EliminationHandler offline, which
        // lists the visual among the objects it hides, and NetPlayer over the
        // wire. A camera that activated the body would quietly undress a
        // corpse: be eliminated while airborne, the camera pulls back, and the
        // mesh of a body that is out of play comes back with it. So this
        // changes how the body is drawn and never whether it exists, and on an
        // inactive body it is a no-op that the owner's next SetActive honours.
        if (ownBodyRenderers == null)
            return;

        UnityEngine.Rendering.ShadowCastingMode mode = show
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

        for (int i = 0; i < ownBodyRenderers.Length; i++)
            if (ownBodyRenderers[i] != null)
                ownBodyRenderers[i].shadowCastingMode = mode;
    }

    /// Back to the resting look -- shadow only, no mesh -- without any say in
    /// whether the body is active. For OnDisable; see the note there.
    private void RestOwnBodyRenderers()
    {
        if (ownBodyRenderers == null)
            return;

        for (int i = 0; i < ownBodyRenderers.Length; i++)
            if (ownBodyRenderers[i] != null)
                ownBodyRenderers[i].shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
    }
}
