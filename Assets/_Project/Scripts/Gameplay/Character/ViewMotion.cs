using UnityEngine;

/*
 * What the view does because the body is moving: step bob, a dip on landing,
 * and a little roll into a strafe.
 *
 * Chris, on how the players move: "it does feel a bit AI / generic in its
 * current state, i dont know what we can do before we move to kinect mo cap".
 * This is one answer to that, and the cheapest one, because it is not
 * animation at all. A first-person camera that travels on a perfectly level
 * line at a constant height is the single loudest "this is a camera, not a
 * person" signal a game can send, and no amount of motion capture on the body
 * fixes it -- in first person you cannot see the body.
 *
 * Presentation only, and reads only. It takes the body's velocity and whether
 * it is on the ground, and it writes an offset and a roll that ViewPerspective
 * adds to the camera. Nothing in the simulation reads any of it. Two machines
 * bobbing differently costs nothing, so none of it is on the wire.
 *
 * Driven by distance travelled rather than by a clock. That is the whole
 * difference between bob that reads as footsteps and bob that reads as
 * seasickness: the phase advances with speed, so walking into a wall at full
 * input and zero speed does not bob, slowing down stretches the stride instead
 * of fading a wobble out, and stopping stops it mid-step rather than
 * continuing to sway.
 *
 * It is called by ViewPerspective rather than running its own LateUpdate, for
 * the same reason NetPlayer calls AbilityLoadout.Simulate from its own tick:
 * the one that owns the camera owns the order. Leaving it to Unity's default
 * execution order across two components that both want the same frame's
 * velocity is a coin toss nobody needs to flip.
 *
 * Deliberately subtle. Every default here is in centimetres and fractions of
 * a degree. The test is that you notice when it is switched off, not when it
 * is on.
 */
public class ViewMotion : MonoBehaviour
{
    [Header("Step bob")]
    [Tooltip("Metres travelled per full stride, two steps. Matches PlaceholderPose's strideLength, so the camera rises and falls in step with the legs rather than against them -- change one and change the other. It was 1.6, which at 5 m/s is 6.25 dips a second against a real run's three: Chris, \"the wobble when walking is a bit too high and school be closer to foot steps\". The RATE was most of that and the height the rest, which is worth knowing because height is the knob everyone reaches for first.")]
    [SerializeField]
    private float strideLength = 3.2f;

    [Tooltip("How far the view rises and falls, in metres. Twice per stride: one dip per foot.")]
    [SerializeField]
    private float verticalBob = 0.021f;

    [Tooltip("How far the view sways side to side, in metres. Once per stride, because you only have one left foot -- this is what stops the bob reading as a bounce.")]
    [SerializeField]
    private float lateralBob = 0.015f;

    [Tooltip("The speed at which bob reaches full strength, in m/s. Below it the bob scales down, so a slow walk is a small one.")]
    [SerializeField]
    private float bobFullAt = 5f;

    [Tooltip("How much of the bob survives crouching. A crouched body does not stride.")]
    [SerializeField, Range(0f, 1f)]
    private float crouchedBob = 0.4f;

    [Tooltip("How much of the bob survives in third person. Low on purpose: a camera on a boom is not attached to anybody's head, and bobbing one reads as the ground shaking.")]
    [SerializeField, Range(0f, 1f)]
    private float thirdPersonBob = 0.15f;

    [Header("Landing")]
    [Tooltip("How far the view drops on landing, in metres per m/s of impact speed. The knees giving: the single clearest difference between landing and being teleported to the floor.")]
    [SerializeField]
    private float dipPerSpeed = 0.012f;

    [Tooltip("The most the view will drop on landing, in metres, however far the fall.")]
    [SerializeField]
    private float maxDip = 0.14f;

    [Tooltip("Impact speed below which there is no dip at all, in m/s. Walking off a kerb is not a landing, and without this every ramp seam and floor join produces one.")]
    [SerializeField]
    private float dipFrom = 4f;

    [Tooltip("Seconds for the dip to spring back. Long enough to read as weight, short enough not to be in the way.")]
    [SerializeField]
    private float dipRecovery = 0.28f;

    [Header("Lean")]
    [Tooltip("Degrees of roll at full sideways speed, into the strafe. Small: this is a hint about which way the weight is, not a racing game.")]
    [SerializeField]
    private float strafeRoll = 0.9f;

    [Tooltip("Seconds for the roll to follow a change of direction.")]
    [SerializeField]
    private float rollSmoothing = 0.12f;

    private ICharacterBody body;
    private float phase;
    private float dip;
    private float dipRate;
    private float roll;
    private float rollRate;
    private bool wasGrounded = true;

    /// The fastest the body was falling at any point since it left the ground,
    /// m/s, positive downward.
    private float fallSpeed;

    /// Where the camera should sit relative to where it would otherwise be, in
    /// the pivot's local space. Metres.
    public Vector3 Offset { get; private set; }

    /// How far the camera should be rolled, in degrees. Positive rolls right.
    public float Roll { get; private set; }

    private void Awake() => body = GetComponent<ICharacterBody>();

    /// Advance one frame. Called by ViewPerspective; see the header for why it
    /// is not a LateUpdate of its own.
    ///
    /// `thirdPerson` is 0 at the eyes and 1 at full boom, and scales the bob
    /// down as the camera leaves the head.
    public void Tick(float dt, float thirdPerson)
    {
        if (body == null || dt <= 0f)
        {
            Offset = Vector3.zero;
            Roll = 0f;
            return;
        }

        Vector3 velocity = body.Velocity;
        float vertical = body.VerticalVelocity;
        bool grounded = body.IsGrounded;

        Vector3 planar = new Vector3(velocity.x, 0f, velocity.z);
        float speed = planar.magnitude;

        Landing(dt, grounded, vertical);
        Bob(dt, speed, grounded, thirdPerson);
        Lean(dt, velocity, thirdPerson);

        wasGrounded = grounded;
    }

    /// The knees giving on impact, and springing back.
    private void Landing(float dt, bool grounded, float vertical)
    {
        // How hard the landing was is the fastest the body fell at any point
        // while it was off the ground, not its speed on the frame it arrived.
        //
        // Reading it on arrival does not work, in two separate ways. By then
        // PlayerMovement has clamped its vertical velocity to -2 and the KCC
        // has zeroed its own, so every landing would read as gentle. And
        // reading it from the previous frame only works while frames and ticks
        // run at about the same rate: over the wire VerticalVelocity comes off
        // the KCC's RealVelocity, which changes once a tick, so at a high frame
        // rate several frames in a row report the same post-landing zero and
        // the dip never fires at all.
        //
        // A running peak has neither problem and does not care about the ratio.
        if (!grounded)
            fallSpeed = Mathf.Max(fallSpeed, -vertical);

        if (grounded && !wasGrounded)
        {
            if (fallSpeed > dipFrom)
                dip = Mathf.Min(maxDip, (fallSpeed - dipFrom) * dipPerSpeed);

            fallSpeed = 0f;
        }

        dip = Mathf.SmoothDamp(dip, 0f, ref dipRate, dipRecovery, Mathf.Infinity, dt);
        if (dip < 0.0005f)
            dip = 0f;
    }

    /// Footsteps, as seen from inside the head.
    private void Bob(float dt, float speed, bool grounded, float thirdPerson)
    {
        float strength = Mathf.Clamp01(speed / Mathf.Max(0.01f, bobFullAt));

        if (body.Stance == Stance.Crouched)
            strength *= crouchedBob;
        else if (body.Stance == Stance.Prone)
            strength = 0f;

        // In the air there are no footsteps. The phase is left where it is
        // rather than reset, so landing continues the stride instead of
        // restarting it on whichever foot happens to be first.
        if (!grounded)
            strength = 0f;

        strength *= Mathf.Lerp(1f, thirdPersonBob, Mathf.Clamp01(thirdPerson));

        if (grounded && speed > 0.1f)
        {
            phase += speed / Mathf.Max(0.1f, strideLength) * Mathf.PI * 2f * dt;
            if (phase > Mathf.PI * 2f)
                phase -= Mathf.PI * 2f;
        }

        // Two dips of the head per stride, one sway. Equal rates would read as
        // a bounce rather than as walking.
        //
        // phase runs 0..2pi over one stride, which is two steps, so
        // |sin(phase)| has a period of half a stride -- one dip per foot --
        // while sin(phase) has a period of one, which is right for the sway
        // because you only have one left foot.
        //
        // The dip is abs() so the head only ever drops below neutral and never
        // rises above it: weight comes down onto a foot, it does not lift you.
        // The peaks land at phase pi/2 and 3pi/2, which is where PlaceholderPose
        // has a leg at full swing -- so the camera dips as a foot plants rather
        // than against it. Both read strideLength for that reason; they have to
        // be the same number.
        float y = -Mathf.Abs(Mathf.Sin(phase)) * verticalBob * strength;
        float x = Mathf.Sin(phase) * lateralBob * strength;

        Offset = new Vector3(x, y - dip, 0f);
    }

    /// A little weight into a strafe.
    private void Lean(float dt, Vector3 velocity, float thirdPerson)
    {
        // Sideways speed in the body's own terms, so this follows where the
        // body is actually sliding rather than which key is down -- being
        // pushed sideways along a wall leans too.
        Vector3 local = transform.InverseTransformDirection(velocity);
        float sideways = Mathf.Clamp(local.x / Mathf.Max(0.01f, bobFullAt), -1f, 1f);

        float want = -sideways * strafeRoll * Mathf.Lerp(1f, thirdPersonBob, Mathf.Clamp01(thirdPerson));
        roll = Mathf.SmoothDamp(roll, want, ref rollRate, rollSmoothing, Mathf.Infinity, dt);
        Roll = roll;
    }

    /// Back to a still camera, for when the owner stops asking.
    public void Rest()
    {
        Offset = Vector3.zero;
        Roll = 0f;
        dip = 0f;
        dipRate = 0f;
        roll = 0f;
        rollRate = 0f;

        // So a body that is put somewhere else while switched off -- a
        // respawn, a teleport, being recovered from out of bounds -- does not
        // land from the fall it was in the middle of when it stopped.
        fallSpeed = 0f;
        wasGrounded = true;
    }
}
