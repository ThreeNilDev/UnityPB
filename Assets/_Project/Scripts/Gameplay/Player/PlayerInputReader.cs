using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputReader : MonoBehaviour
{
    [SerializeField]
    private PlayerStateMachine stateMachine;

    [SerializeField]
    private InputActionReference moveAction;

    [SerializeField]
    private InputActionReference lookAction;

    [SerializeField]
    private PlayerLook look;

    [SerializeField]
    private float mouseSensitivity = 0.1f;

    [SerializeField]
    private float stickTurnSpeed = 180f;

    [SerializeField]
    private InputActionReference attackAction;

    [SerializeField]
    private CoverMarkerDisplay coverMarkers;

    [Tooltip("Optional. On-screen stick for touch; added to the Move action rather than replacing it.")]
    [SerializeField]
    private TouchMoveStick touchMove;

    [Tooltip("Optional. On-screen fire button for touch; ORed with the Attack action.")]
    [SerializeField]
    private TouchHoldButton touchFire;

    [Tooltip("Optional. On-screen crouch button for touch; ORed with the Crouch action.")]
    [SerializeField]
    private TouchHoldButton touchCrouch;

    [SerializeField]
    private InputActionReference crouchAction;

    private void Awake()
    {
        UIInputBootstrap.EnsureEventSystem();
    }

    private void OnEnable()
    {
        if (moveAction == null || lookAction == null || attackAction == null || crouchAction == null)
        {
            Debug.LogError(
                $"{name}: PlayerInputReader missing input action assignments. moveAction={moveAction}, lookAction={lookAction}, attackAction={attackAction}, crouchAction={crouchAction}",
                this);
            enabled = false;
            return;
        }

        moveAction.action.Enable();
        lookAction.action.Enable();
        attackAction.action.Enable();
        crouchAction.action.Enable();

        if (!UnityEngine.Device.Application.isMobilePlatform)
            Cursor.lockState = CursorLockMode.Locked;

        if (coverMarkers != null)
            coverMarkers.CoverSelected += stateMachine.RequestCover;
    }

    private void OnDisable()
    {
        if (moveAction != null)
            moveAction.action.Disable();
        if (lookAction != null)
            lookAction.action.Disable();
        if (attackAction != null)
            attackAction.action.Disable();
        if (crouchAction != null)
            crouchAction.action.Disable();

        Cursor.lockState = CursorLockMode.None;
        if (coverMarkers != null)
            coverMarkers.CoverSelected -= stateMachine.RequestCover;
    }

    private void Update()
    {
        if (moveAction == null || lookAction == null || attackAction == null || crouchAction == null)
            return;

        Vector2 move = moveAction.action.ReadValue<Vector2>();
        if (touchMove != null)
            move = Vector2.ClampMagnitude(move + touchMove.Value, 1f);
        stateMachine.SetMoveIntent(move);
        bool fire = attackAction.action.IsPressed();
        if (touchFire != null)
            fire |= touchFire.Held;
        stateMachine.SetFireIntent(fire);

        Vector2 lookInput = lookAction.action.ReadValue<Vector2>();
        bool fromPointer = lookAction.action.activeControl?.device is Pointer;

        Vector2 lookDelta = fromPointer
            ? lookInput * mouseSensitivity
            : lookInput * stickTurnSpeed * Time.deltaTime;

        look.AddLook(lookDelta);

        bool crouchDown = crouchAction.action.WasPressedThisFrame();
        bool crouchHeld = crouchAction.action.IsPressed();
        if (touchCrouch != null)
        {
            crouchDown |= touchCrouch.PressedThisFrame;
            crouchHeld |= touchCrouch.Held;
        }
        stateMachine.SetStanceButton(crouchDown, crouchHeld);
    }
}
