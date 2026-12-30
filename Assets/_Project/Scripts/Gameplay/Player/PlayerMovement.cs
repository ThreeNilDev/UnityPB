using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = MoveTuning.Speed;
    [SerializeField] private float coverMoveSharpness = 12f;

    [Tooltip("Upward speed at take-off, m/s. Against riseGravity this clears 1.29 m, and the height is not free to lower: TestArena's bunkers are 1.2 m, so the apex is what decides whether you can get on top of cover.")]
    [SerializeField] private float jumpSpeed = MoveTuning.JumpSpeed;

    [Tooltip("Gravity while going up, m/s per second. Separate from the fall because a symmetric arc is what a thrown rock does: a person drives off the ground and is then simply falling, so the descent is the faster half.")]
    [SerializeField] private float riseGravity = MoveTuning.RiseGravity;

    [Tooltip("Gravity while going down, m/s per second. About 1.7x the rise. Applies to every descent, not just the back half of a jump -- stepping off a ledge should feel the same as coming down from one.")]
    [SerializeField] private float fallGravity = MoveTuning.FallGravity;

    [Tooltip("Gravity while going up with jump already released, m/s per second. This is what makes the height variable: let go early and the rise is cut short. A third gravity rather than a velocity cut, because a velocity cut is a corner and is not available over the wire at all -- see MoveTuning.CutGravity.")]
    [SerializeField] private float cutGravity = MoveTuning.CutGravity;

    [Tooltip("How long after walking off an edge a jump still counts.")]
    [SerializeField] private float coyoteTime = 0.12f;

    [Tooltip("How long a jump pressed just before landing is remembered for.")]
    [SerializeField] private float jumpBuffer = 0.12f;

    [Header("Acceleration")]
    [Tooltip("How fast the body picks up speed on the ground, m/s per second. 60 against a 5 m/s top speed is a twelfth of a second to full pace -- a body with mass, not a body that is slow. Set it very high to go back to the old instant movement.")]
    [SerializeField] private float groundAcceleration = MoveTuning.GroundAcceleration;

    [Tooltip("How fast the body sheds speed on the ground with nothing pressed, m/s per second. Slightly less than the acceleration, so stopping takes marginally longer than starting.")]
    [SerializeField] private float groundFriction = MoveTuning.GroundFriction;

    [Tooltip("How fast the body can change its horizontal speed in the air, m/s per second. Far lower on purpose: it is what makes a jump commit to its arc instead of being steered like a hovering camera, and it is the whole reason the number is separate.")]
    [SerializeField] private float airAcceleration = MoveTuning.AirAcceleration;

    private CharacterController controller;

    /// Horizontal velocity, world space, y always zero. State rather than
    /// something recomputed from the input each frame: that is the entire
    /// difference between a body with mass and a camera on rails.
    private Vector3 planarVelocity;
    private Vector2 moveInput;
    private float verticalVelocity;
    private float actionMultiplier = 1f;
    private float abilitySpeedScale = 1f;
    private float abilityJumpScale = 1f;
    private float stanceMultiplier = 1f;
    private Vector3 leanOffset;
    public Vector3 ColliderOffset => leanOffset;
    private float standingHeight;

    private float groundedUntil;
    private float jumpQueuedUntil;
    private bool jumpHeld;

    /// Whether the rise currently in progress may be cut short by letting go.
    ///
    /// It exists to keep the teleport out of this. A blink hands the body an
    /// upward velocity through Launch, and nobody is holding jump when that
    /// happens, so without the flag every upward blink would be cut to a third
    /// of its height by a button the player had no reason to be touching.
    private bool jumpCuttable;
    private bool airborne;
    private float peakY;

    public float MoveSpeed => moveSpeed;
    public float StanceMultiplier => stanceMultiplier;
    public float Radius => controller.radius;
    public float StandingHeight => standingHeight;
    public float CurrentHeight => controller.height;

    public bool IsGrounded => controller.isGrounded;
    public float VerticalVelocity => verticalVelocity;

    /// How far the last fall was, in metres, measured from the highest point
    /// reached rather than from where the fall began — so stepping off a roof
    /// counts the whole drop. Nothing acts on it yet; it is here so the
    /// multi-storey test scene can show a number to tune fall damage against.
    public float LastFallDistance { get; private set; }

    /// Ask to jump. Queued rather than applied, so a press a moment before
    /// landing is not thrown away: see Update.
    public void RequestJump() => jumpQueuedUntil = Time.time + jumpBuffer;

    /// Forget the fall in progress: no speed, no queued jump, no recorded
    /// drop. For anything that moves a body somewhere else without it having
    /// travelled there — being recovered from out of bounds now, Teleport
    /// next. Without this the speed built up on the way down carries into the
    /// arrival, and the distance covered is reported as a fall.
    public void CancelFall()
    {
        verticalVelocity = 0f;
        jumpQueuedUntil = 0f;
        groundedUntil = 0f;
        airborne = false;
        LastFallDistance = 0f;

        // Horizontal momentum goes with it, now that there is any. This method
        // is for a body that arrived somewhere without having travelled there,
        // and a body that did not travel is not still moving. It costs a
        // teleport its run-up, which is a fair price and arguably the point:
        // a blink that kept your speed would be a free sprint through a wall.
        planarVelocity = Vector3.zero;
    }

    /// Leave the body travelling at this world velocity, horizontal and
    /// vertical both. For an ability that puts you somewhere *moving* -- a
    /// blink you aimed -- as against CancelFall, which is for arriving
    /// somewhere having not travelled at all.
    ///
    /// Call it after CancelFall rather than instead of it: the fall
    /// bookkeeping has to be cleared whatever happens next, or the distance
    /// the blink covered is reported as a drop. This only writes the two
    /// velocities.
    ///
    /// The vertical part is set, not added. A blink upward while falling
    /// has to stop the fall to be a boost at all, and adding would make the
    /// same cast behave differently depending on how long you had been in
    /// the air -- which is the opposite of something you can learn to aim.
    public void Launch(Vector3 velocity)
    {
        verticalVelocity = velocity.y;
        planarVelocity = new Vector3(velocity.x, 0f, velocity.z);

        // Not cuttable: this rise is not a jump and nobody is holding a button
        // for it. Without this an upward blink would be cut to a third of its
        // height by the jump button simply not being pressed.
        jumpCuttable = false;

        // `airborne` is deliberately left as CancelFall left it, false. Set it
        // true here and TrackFall would not re-initialise peakY on the next
        // frame, so the height the blink lifted you would be measured as a
        // fall from wherever you were before it. Leaving it false means the
        // first airborne frame after the arrival re-reads the peak from the
        // arrival, which is the arc that actually happened. CancelFall has
        // already cleared the coyote window, so there is no free second jump
        // waiting either.
    }

    /// Which gravity applies this frame.
    ///
    /// Rising counts as rising whether the body got there by jumping or by
    /// being thrown, but only a JUMP may be cut: see jumpCuttable.
    private float Gravity()
    {
        if (verticalVelocity <= 0f)
            return fallGravity;

        return jumpCuttable && !jumpHeld ? cutGravity : riseGravity;
    }

    /// Whether the jump button is down right now, as against the press edge
    /// RequestJump takes. Pushed every frame by whatever is driving the body;
    /// a body nothing tells, a bot say, simply never jumps.
    public void SetJumpHeld(bool held) => jumpHeld = held;

    public void SetRadius(float radius) => controller.radius = radius;
    public void SetMoveInput(Vector2 input) => moveInput = Vector2.ClampMagnitude(input, 1f);
    public void SetSpeedMultiplier(float multiplier) => actionMultiplier = multiplier;
    public void SetStanceMultiplier(float multiplier) => stanceMultiplier = multiplier;

    /// A third multiplier channel, separate from the sprint one that
    /// RunningToCoverState owns and the stance one that PlayerStance owns,
    /// because all three can apply at once and a single field would mean
    /// whichever wrote last won.
    ///
    /// Abilities do not hold their effect: every tick starts from neutral
    /// here and each assigned ability scales it back in, so the total is
    /// derived rather than accumulated. Nothing can get stuck on, two
    /// abilities stack by multiplying, and there is no enter/exit
    /// bookkeeping to go wrong when one is unassigned mid-round.
    public void ResetAbilityScales()
    {
        abilitySpeedScale = 1f;
        abilityJumpScale = 1f;
    }

    public void ScaleAbilitySpeed(float scale) => abilitySpeedScale *= scale;

    public void ScaleAbilityJump(float scale) => abilityJumpScale *= scale;

    public void SetHeight(float height)
    {
        controller.height = height;
        ApplyCenter();
    }

    public void SetColliderOffset(Vector3 localOffset)
    {
        leanOffset = new Vector3(localOffset.x, 0f, localOffset.z);
        ApplyCenter();
    }

    public void ResetColliderOffset()
    {
        leanOffset = Vector3.zero;
        ApplyCenter();
    }

    private void ApplyCenter()
    {
        float y = (controller.height - standingHeight) * 0.5f;
        controller.center = new Vector3(leanOffset.x, y, leanOffset.z);
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        standingHeight = controller.height;
        ApplyCenter();
    }

    private void Update()
    {
        Vector3 move = transform.right * moveInput.x + transform.forward * moveInput.y;

        bool grounded = controller.isGrounded;
        if (grounded)
            groundedUntil = Time.time + coyoteTime;

        TrackFall(grounded);

        if (grounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        // Both windows are small, and both are there because
        // CharacterController.isGrounded flickers off for single frames on
        // slopes and at the seam between two colliders — which describes most
        // of a ramp and every floor join in the building scene. Without them a
        // jump pressed on a ramp, or a fraction early while landing, is simply
        // eaten, and it reads as the button not working.
        if (Time.time <= jumpQueuedUntil && Time.time <= groundedUntil)
        {
            verticalVelocity = jumpSpeed * abilityJumpScale;
            jumpQueuedUntil = 0f;
            groundedUntil = 0f;
            jumpCuttable = true;
        }

        // Up at one of two rates, down at a third. The branch is on the
        // velocity and not on `airborne`, because the apex is the moment the
        // arc changes and `airborne` is true either side of it. At exactly
        // zero it takes the fall rate, which is the apex itself and is where
        // the heaviest of them should start.
        //
        // It reads AFTER the jump has been applied above, so the take-off
        // frame is unambiguously a rise. That ordering is the whole of why
        // this is a few lines and not a state machine.
        verticalVelocity += Gravity() * Time.deltaTime;

        // Where the body is trying to get to, and then the part that makes it
        // feel like a body: it travels toward that rather than arriving at it.
        //
        // MoveTowards and not Lerp. A lerp toward a target is exponential and
        // its result depends on how the frame was chopped up, which is wrong
        // here for the same reason it is wrong in a tick: two machines running
        // at different frame rates would accelerate differently. A fixed rate
        // times dt is exact, and it is also the same arithmetic NetPlayer now
        // does, so the two bodies agree.
        Vector3 wish = move * (moveSpeed * actionMultiplier * stanceMultiplier * abilitySpeedScale);

        float rate = grounded
            ? (wish.sqrMagnitude > 0.0001f ? groundAcceleration : groundFriction)
            : airAcceleration;

        planarVelocity = Vector3.MoveTowards(planarVelocity, wish, rate * Time.deltaTime);

        Vector3 velocity = planarVelocity;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private void TrackFall(bool grounded)
    {
        if (!grounded)
        {
            if (!airborne)
            {
                airborne = true;
                peakY = transform.position.y;
            }

            peakY = Mathf.Max(peakY, transform.position.y);
            return;
        }

        if (!airborne)
            return;

        airborne = false;
        LastFallDistance = Mathf.Max(0f, peakY - transform.position.y);
    }

    public void MoveTo(Vector3 worldPosition, float deltaTime)
    {
        Vector3 flat = new Vector3(worldPosition.x, transform.position.y, worldPosition.z);
        Vector3 delta = Vector3.Lerp(transform.position, flat, coverMoveSharpness * deltaTime) - transform.position;
        delta.y = verticalVelocity * deltaTime;
        controller.Move(delta);

        // A run to cover drives the position directly and never touches the
        // velocity, so whatever was there when cover took over would still be
        // there when it hands back -- and the body would lurch off in that
        // direction on the first frame of being controllable again. Kept at
        // zero throughout instead, so control resumes from standing.
        planarVelocity = Vector3.zero;
    }
}
