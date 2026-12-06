using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float coverMoveSharpness = 12f;

    [Tooltip("Upward speed at take-off. 7 against gravity -20 clears about 1.2 m.")]
    [SerializeField] private float jumpSpeed = 7f;

    [Tooltip("How long after walking off an edge a jump still counts.")]
    [SerializeField] private float coyoteTime = 0.12f;

    [Tooltip("How long a jump pressed just before landing is remembered for.")]
    [SerializeField] private float jumpBuffer = 0.12f;

    private CharacterController controller;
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
    }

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
        }

        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move * moveSpeed * actionMultiplier * stanceMultiplier * abilitySpeedScale;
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
    }
}
