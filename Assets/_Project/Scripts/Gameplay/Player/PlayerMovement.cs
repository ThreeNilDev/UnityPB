using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float gravity = -20f;
    [SerializeField] private float coverMoveSharpness = 12f;

    private CharacterController controller;
    private Vector2 moveInput;
    private float verticalVelocity;
    private float actionMultiplier = 1f;
    private float stanceMultiplier = 1f;
    private Vector3 leanOffset;
    public Vector3 ColliderOffset => leanOffset;
    private float standingHeight;

    public float MoveSpeed => moveSpeed;
    public float StanceMultiplier => stanceMultiplier;
    public float Radius => controller.radius;
    public float StandingHeight => standingHeight;
    public float CurrentHeight => controller.height;

    
    public void SetRadius(float radius) => controller.radius = radius;
    public void SetMoveInput(Vector2 input) => moveInput = Vector2.ClampMagnitude(input, 1f);
    public void SetSpeedMultiplier(float multiplier) => actionMultiplier = multiplier;
    public void SetStanceMultiplier(float multiplier) => stanceMultiplier = multiplier;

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

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = move * moveSpeed * actionMultiplier * stanceMultiplier;
        velocity.y = verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    public void MoveTo(Vector3 worldPosition, float deltaTime)
    {
        Vector3 flat = new Vector3(worldPosition.x, transform.position.y, worldPosition.z);
        Vector3 delta = Vector3.Lerp(transform.position, flat, coverMoveSharpness * deltaTime) - transform.position;
        delta.y = verticalVelocity * deltaTime;
        controller.Move(delta);
    }
}