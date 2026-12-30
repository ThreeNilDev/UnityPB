using UnityEngine;

/*
 * Poses the generated mannequin by hand while it has no animation clips.
 *
 * It exists so that per-body-part damage can be tested today. The hitboxes
 * ride on the bones, so a body that stood in a T-pose would have its arms
 * sticking out sideways as a pair of free targets, and a crouch or prone that
 * did not move the bones would leave the hitboxes standing up while the
 * camera went down. This keeps the shape that can be shot roughly the shape
 * of a person doing what the body is doing.
 *
 * **Rewritten 2026-12-29.** Chris: "it doesnt really move like a human ...
 * the arm movement to me and the way it jumps feels like it should be for a
 * robot rather than a human". It was right about that, and the reason is
 * worth keeping rather than just the fix.
 *
 * **The old version was a pure sine on four joints, and a sine is the shape
 * of a pendulum, not of a walk.** A pendulum spends equal time at every part
 * of its swing, so both legs moved identically and at the same rate all the
 * way round. A real stride does not: the foot is PLANTED for about 60% of the
 * cycle and in the air for 40%, and those two halves are completely different
 * motions -- the planted leg rotates slowly and evenly as the body passes
 * over it, and the free leg whips through in less time than that. Splitting
 * the cycle into stance and swing is the single biggest thing here, and
 * everything else is detail on top of it.
 *
 * Four more things that each said "machine" on their own:
 *
 *   The arms did not move at all. They were locked in a gun hold at every
 *   speed. Even carrying a weapon the shoulders counter-rotate against the
 *   hips, and a body walking with dead arms is the clearest tell there is.
 *
 *   The trunk did not move at all. Hips and chest counter-rotate on every
 *   step, the body rises twice a cycle as it passes over each leg, and it
 *   sways onto whichever foot is down. None of that was there, so the torso
 *   was a crate being carried along by two legs.
 *
 *   The knee used Max(0, cos), which has a CORNER in it. A corner in an angle
 *   is a visible snap however small the amplitude, and no amount of reducing
 *   the swing hides it. Nothing here has a corner any more.
 *
 *   The feet were not driven at all. Flat feet on rotating legs skate, and
 *   skating reads as "sliding prop" rather than "walking person". They are
 *   wired now, which is why this component gained two bone references and
 *   both builders had to change.
 *
 * Crude on purpose, still. It is arithmetic rather than captured motion and
 * it stops the moment any real clip is assigned -- CharacterAnimator switches
 * it off and turns the Animator on. **Everything in here is deleted by the
 * first clip that lands**, which Chris knew when he asked for it: clips are
 * all-or-nothing, so one of them switches this off for the whole body.
 *
 * It only understands the mannequin's own skeleton, whose bones all rest at
 * identity rotation with +X right, +Y up and +Z forward; on a Mixamo or
 * Kinect rig the bone axes differ and these angles would bend the wrong way,
 * which is why it is not used there.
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

    [Tooltip("Optional. Without these the legs still swing but the feet stay flat and skate, which is most of what made the old version read as a machine.")]
    [SerializeField] private Transform leftFoot;
    [SerializeField] private Transform rightFoot;

    [Header("Shape")]
    [Tooltip("Metres travelled per full stride cycle (two steps). Must match ViewMotion's strideLength, or the camera dips against the legs instead of with them.")]
    [SerializeField] private float strideLength = 3.2f;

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

    [Header("Gait")]
    [Tooltip("What fraction of a step the foot spends on the ground. About 0.6 in a real walk and a little less at a run; it is what makes the two legs do different things at the same moment, which a sine cannot.")]
    [SerializeField, Range(0.4f, 0.8f)] private float stanceFraction = 0.6f;

    [Tooltip("How far the thigh swings from the hip at full pace, in degrees, measured from the middle of the stride to either end.")]
    [SerializeField] private float thighSwing = 32f;

    [Tooltip("How far the knee folds at the peak of the swing, in degrees. A straight leg thrown forward is a stilt.")]
    [SerializeField] private float kneeSwingBend = 62f;

    [Tooltip("How far the knee gives as the foot takes the weight, in degrees. Small, and it is most of what stops a walk looking like stilts.")]
    [SerializeField] private float kneeStanceGive = 13f;

    [Tooltip("Speed at which the gait is at full size, in m/s. Below it everything scales down together rather than the stride shortening, which is a cheat, but it is a cheat nobody can see.")]
    [SerializeField] private float fullGaitAt = 5f;

    [Header("Carry")]
    [Tooltip("How far the arms counter-swing against the legs at full pace, in degrees. Small, because these arms are holding a weapon rather than swinging free -- but not zero, which is what they were.")]
    [SerializeField] private float armCounterSwing = 16f;

    [Tooltip("How far the hips and the chest turn against each other on each step, in degrees. The trunk is where a walk reads from at a distance, and this is why a body with still shoulders looks carried rather than walking.")]
    [SerializeField] private float trunkTwist = 7f;

    [Tooltip("How far the body rises as it passes over the planted leg, in metres. TWICE a cycle, once per step, which is the rhythm ViewMotion's camera bob already uses.")]
    [SerializeField] private float bodyRise = 0.035f;

    [Tooltip("How far the hips shift onto the foot that is down, in metres. Once a cycle, not twice -- it is weight moving from one side to the other.")]
    [SerializeField] private float weightShift = 0.028f;

    [Header("Idle and landing")]
    [Tooltip("How far the chest rises and falls when standing still, in metres. A body with no breath in it is a statue, and a statue holding a gun is the other way this read as a machine.")]
    [SerializeField] private float breathDepth = 0.008f;

    [Tooltip("Breaths a second when standing still.")]
    [SerializeField] private float breathRate = 0.22f;

    [Tooltip("How far the knees give on landing, in degrees, on top of whatever the gait is doing. A body that lands rigid has no weight.")]
    [SerializeField] private float landingGive = 34f;

    [Tooltip("How long the landing give takes to come back out, in seconds.")]
    [SerializeField]
    private float landingRecovery = 0.3f;

    [Tooltip("Vertical speed at which the body is considered to be going fully up or fully down, in m/s. It is what turns a jump from a pose into a sequence -- push off, tuck at the top, reach for the floor -- so it wants to be the jump's own launch speed, which is why it reads MoveTuning rather than carrying a number of its own.")]
    [SerializeField]
    private float jumpSpeedScale = MoveTuning.JumpSpeed;

    [Tooltip("How far apart the legs stay in the air, in degrees. Nobody jumps with their feet together, and two legs in exactly the same place is most of why the old jump read as a machine. The stride's phase is frozen while airborne, so whichever leg was forward stays forward -- which is what actually happens when you jump out of a run.")]
    [SerializeField]
    private float airSplit = 14f;

    private Transform[] bones;
    private Quaternion[] restRotations;
    private Vector3 hipsRest;

    private float crouchW, proneW, airW;
    private float phase;
    private float gestureT = 1f;
    private int seenGestures;

    /// How much landing give is still being paid off, 1 at the moment of
    /// impact. Driven by airW falling rather than by a grounded event,
    /// because airW is already smoothed and a single frame of ground contact
    /// on a ramp seam should not trigger a landing.
    private float landed;
    private float wasAir;

    /// Where the breathing cycle is. Seconds, not frames.
    private float breath;

    /// Where in a jump the body is: +1 up, 0 at the apex, -1 down. Held as
    /// a field because ThighBase and KneeBase both read it and they are
    /// called from Leg, once per leg.
    private float up;

    private void Awake()
    {
        bones = new[]
        {
            hips, spine, chest, neck,
            leftUpperArm, leftLowerArm, rightUpperArm, rightLowerArm,
            leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg,
            leftFoot, rightFoot,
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

        // A landing is airW on its way DOWN, caught as an edge and then paid
        // off on a clock. Reading "grounded this frame" instead would fire on
        // every ramp seam, which is the flicker airW exists to smooth out.
        if (wasAir > 0.5f && airW <= 0.5f)
            landed = 1f;
        wasAir = airW;
        landed = Mathf.MoveTowards(landed, 0f, dt / Mathf.Max(0.01f, landingRecovery));

        if (driver.Gestures != seenGestures)
        {
            seenGestures = driver.Gestures;
            gestureT = 0f;
        }
        gestureT = Mathf.Min(1f, gestureT + dt / 0.6f);

        // ---- gait

        Vector3 v = driver.LocalVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;

        // Where in a jump the body is: +1 going up hard, 0 at the apex, -1
        // coming down hard. The old version had no such idea and held ONE
        // tucked pose for the whole flight, which is a mannequin being
        // carried through an arc. A jump is three different shapes -- push
        // off, tuck at the top, reach for the floor -- and they are all
        // readable from this one number.
        up = Mathf.Clamp(v.y / Mathf.Max(0.1f, jumpSpeedScale), -1f, 1f);
        float moving = Mathf.Clamp01(speed / Mathf.Max(0.1f, fullGaitAt));

        phase += speed / Mathf.Max(0.1f, strideLength) * dt * (1f - airW);
        phase -= Mathf.Floor(phase);

        // How big the whole gait is. Scaled down crouched and down again
        // prone, and off entirely when standing still -- but eased to zero
        // rather than cut at a threshold, which is what the old `if (speed <
        // 0.1f) swing = 0` did and why stopping snapped the legs straight.
        float gait = moving * (standW + 0.55f * crouchW + 0.35f * proneW) * (1f - airW);

        // The legs swing toward where the body is actually going, so a strafe
        // steps sideways instead of walking forward on the spot.
        Vector3 dir = speed > 0.1f ? new Vector3(v.x, 0f, v.z) / speed : Vector3.forward;
        Vector3 swingAxis = Vector3.Cross(Vector3.up, dir);

        // The two legs are half a cycle apart, which is the only thing they
        // have in common: Leg() below gives each of them a different motion
        // at any given moment, which is the whole point of the rewrite.
        Leg(8, 9, 12, phase, gait, swingAxis);
        Leg(10, 11, 13, phase + 0.5f, gait, swingAxis);

        // ---- hips and spine

        // Up twice a cycle, as the body passes over each planted leg, and
        // across once, as the weight moves from one foot to the other. Two
        // different rhythms on the same clock, which is what stops the trunk
        // reading as a single wobble.
        float rise = bodyRise * gait * -Mathf.Cos(phase * 4f * Mathf.PI);
        float sway = weightShift * gait * Mathf.Sin(phase * 2f * Mathf.PI);

        // Breathing, when there is no gait to hide it. Rate is per second and
        // has nothing to do with the stride, which is the point: a body that
        // breathed in time with its feet would be eerie.
        breath += dt * breathRate;
        float idle = (1f - moving) * standW * (1f - airW);
        float breathe = breathDepth * idle * Mathf.Sin(breath * 2f * Mathf.PI);

        hips.localPosition = hipsRest + new Vector3(
            sway,
            rise + breathe - crouchDrop * crouchW - (hipsRest.y - proneHipHeight) * proneW,
            -0.1f * crouchW - proneHipsBack * proneW);

        // The trunk twists against itself: hips one way, chest the other,
        // once a cycle. Around the world's up rather than the body's, so it
        // is still a twist when the body is prone.
        float twist = trunkTwist * gait * Mathf.Sin(phase * 2f * Mathf.PI);
        Set(0, Quaternion.Euler(90f * proneW, -twist, 0f));

        float pitch = driver.LookPitch * pitchFollow * (1f - proneW);
        Set(1, Quaternion.Euler(25f * crouchW, twist * 0.5f, 0f));

        // A little lean into the turn as well as the twist, which is what a
        // chest does over a planted foot.
        Set(2, Quaternion.Euler(
            20f * crouchW + pitch + breathe * 160f,
            twist,
            -twist * 0.35f));

        // Lying face down, the head tips back to look ahead.
        Set(3, Quaternion.Euler(-70f * proneW, 0f, 0f));

        // ---- arms: holding a gun in front, or reaching ahead when prone

        Quaternion leftHold = Quaternion.Euler(0f, 35f, 70f);
        Quaternion rightHold = Quaternion.Euler(0f, -30f, -70f);
        Quaternion leftProne = Quaternion.Euler(0f, 0f, -80f);
        Quaternion rightProne = Quaternion.Euler(0f, 0f, 80f);

        // Counter-swing. The left arm goes forward with the RIGHT leg, which
        // is the diagonal a body walks on, so the sign is opposite the leg's.
        // Small, because these arms are carrying a weapon rather than hanging
        // free -- and the old version's zero is what made the top half of the
        // body look switched off.
        float armSwing = armCounterSwing * gait * Mathf.Sin(phase * 2f * Mathf.PI);
        Quaternion leftCounter = Quaternion.AngleAxis(armSwing, swingAxis);
        Quaternion rightCounter = Quaternion.AngleAxis(-armSwing, swingAxis);

        Quaternion rightUpper = Quaternion.Slerp(rightHold, rightProne, proneW);

        // A cast throws the right arm up and back down: half a sine over 0.6 s.
        float gesture = Mathf.Sin(gestureT * Mathf.PI);
        rightUpper = Quaternion.Slerp(rightUpper, Quaternion.Euler(0f, 0f, 80f), gesture * (1f - proneW));

        Set(4, leftCounter * Quaternion.Slerp(leftHold, leftProne, proneW));
        Set(5, Quaternion.Euler(0f, Mathf.Lerp(95f, 30f, proneW) - armSwing * 0.6f, 0f));
        Set(6, rightCounter * rightUpper);
        Set(7, Quaternion.Euler(0f, (Mathf.Lerp(-80f, -30f, proneW) + armSwing * 0.6f) * (1f - gesture), 0f));
    }

    /// One leg, from its own place in the cycle.
    ///
    /// `p` is where this leg is, 0 to 1, and the two legs are given phases
    /// half a cycle apart. Inside, the cycle is split in two:
    ///
    ///   STANCE, 0 to stanceFraction. The foot is on the ground and does not
    ///   move; the body travels over it. So the thigh rotates evenly from
    ///   forward to back across the whole of it -- a straight line, not a
    ///   curve, because the body's speed is steady. The knee gives a little
    ///   as the weight arrives and straightens again, and the ankle rolls
    ///   from heel to toe.
    ///
    ///   SWING, stanceFraction to 1. The foot is in the air and has to get
    ///   from behind the body to in front of it in the time that is left,
    ///   which is less than the stance took. So it is faster, it is eased at
    ///   both ends rather than linear, and the knee folds up out of the way
    ///   in the middle of it.
    ///
    /// That difference between the halves is what a sine cannot do and what a
    /// walk is made of. Everything else here is decoration on it.
    private void Leg(int thighIndex, int kneeIndex, int footIndex, float p, float gait, Vector3 swingAxis)
    {
        p -= Mathf.Floor(p);

        float stance = Mathf.Clamp(stanceFraction, 0.4f, 0.8f);

        float thigh;
        float knee;
        float ankle;

        if (p < stance)
        {
            // 0 at heel strike, 1 at toe-off.
            float t = p / stance;

            // Forward to back, evenly. This is the half that carries the body.
            thigh = Mathf.Lerp(1f, -1f, t);

            // Give as the weight arrives, gone by the time it leaves. Sin
            // over the whole of stance, so it has no corner at either end.
            knee = kneeStanceGive * Mathf.Sin(t * Mathf.PI);

            // Heel down, flat, then up onto the toe. Shifted late so the push
            // happens at the end of the step rather than through all of it.
            ankle = Mathf.Lerp(-10f, 26f, Smooth(Mathf.Clamp01((t - 0.45f) / 0.55f)));
        }
        else
        {
            // 0 at toe-off, 1 at the next heel strike.
            float t = (p - stance) / (1f - stance);
            float eased = Smooth(t);

            // Back to front, eased at both ends: the leg accelerates away
            // from the ground and settles before it lands rather than
            // arriving at full speed, which is what a linear swing does and
            // why a linear swing stamps.
            thigh = Mathf.Lerp(-1f, 1f, eased);

            // Folded in the middle of the swing and straight again by the
            // landing. Sin over the whole of swing, so again no corner.
            knee = kneeSwingBend * Mathf.Sin(t * Mathf.PI);

            // Toe-off carries into the air, then the foot levels and the toe
            // comes up ready for the heel to land first.
            ankle = Mathf.Lerp(26f, -10f, Smooth(Mathf.Clamp01(t / 0.6f)));
        }

        float landGive = landingGive * landed;

        // In the air the gait is zero, so without this both legs would sit in
        // exactly the same place -- and two legs in the same place is a doll.
        // The stride's phase stops advancing while airborne, so whichever leg
        // was forward stays forward, which is what a jump out of a run looks
        // like.
        float split = airSplit * airW * Mathf.Sin(p * 2f * Mathf.PI);

        Set(thighIndex,
            Quaternion.AngleAxis(thighSwing * gait * thigh + split, swingAxis)
                * Quaternion.Euler(ThighBase(), 0f, 0f));

        Set(kneeIndex, Quaternion.Euler(KneeBase() + knee * gait + landGive, 0f, 0f));

        if (footIndex < bones.Length && bones[footIndex] != null)
        {
            // The ankle undoes the thigh and the knee as well as doing its
            // own thing, so the sole stays near the floor through the step
            // instead of riding round with the leg. That is the difference
            // between walking and skating, and it is why the feet had to be
            // wired at all.
            float counter = -(knee * gait + landGive) - ThighBase() - KneeBase();
            Set(footIndex, Quaternion.Euler(counter * 0.5f + ankle * gait, 0f, 0f));
        }
    }

    /// How far the thighs sit forward before the gait is added: tucked when
    /// crouched, and in the air whatever part of the jump this is.
    ///
    /// Tuck peaks at the APEX, where |up| is 0, and unwinds at both ends --
    /// legs trailing as you leave the ground, legs reaching for the floor as
    /// you come down. The reach is the half that matters: it is what makes a
    /// landing look prepared for rather than arrived at.
    private float ThighBase()
    {
        float tuck = 1f - Mathf.Abs(up);
        float reach = Mathf.Clamp01(-up);
        return -60f * crouchW + airW * (1f - proneW) * (-48f * tuck + 14f * reach);
    }

    /// How far the knees are bent before the gait is added. Folded at the
    /// apex, straightening on the way down so the legs are under the body
    /// when it lands -- and then the landing give takes over, which is a
    /// separate term and deliberately so: one is a shape and the other is a
    /// thing that happens to you.
    private float KneeBase()
    {
        float tuck = 1f - Mathf.Abs(up);
        float reach = Mathf.Clamp01(-up);
        return 120f * crouchW + airW * (1f - proneW) * (88f * tuck + 12f * reach);
    }

    /// Smoothstep. Eases both ends, and more to the point has no corner,
    /// which Max(0, cos) -- what this replaces -- does.
    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private void Set(int index, Quaternion delta)
    {
        Transform bone = bones[index];
        if (bone != null)
            bone.localRotation = restRotations[index] * delta;
    }
}
