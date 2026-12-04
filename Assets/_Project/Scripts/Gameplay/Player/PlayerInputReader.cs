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

    [SerializeField]
    private InputActionReference crouchAction;

    private void OnEnable()
    {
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
        moveAction.action.Disable();
        lookAction.action.Disable();
        attackAction.action.Disable();
        crouchAction.action.Disable();

        Cursor.lockState = CursorLockMode.None;
        if (coverMarkers != null)
            coverMarkers.CoverSelected -= stateMachine.RequestCover;
    }

    private void Update()
    {
        stateMachine.SetMoveIntent(moveAction.action.ReadValue<Vector2>());
        stateMachine.SetFireIntent(attackAction.action.IsPressed());

        Vector2 lookInput = lookAction.action.ReadValue<Vector2>();
        bool fromPointer = lookAction.action.activeControl?.device is Pointer;

        Vector2 lookDelta = fromPointer
            ? lookInput * mouseSensitivity
            : lookInput * stickTurnSpeed * Time.deltaTime;

        look.AddLook(lookDelta);

        stateMachine.SetStanceButton(
            crouchAction.action.WasPressedThisFrame(),
            crouchAction.action.IsPressed()
        );

        // if (crouchAction.action.WasPressedThisFrame())
        // {
        //     Debug.Log("crouch pressed");
        //     stateMachine.RequestCrouchToggle();
        // }
        // stateMachine.SetRiseIntent(crouchAction.action.IsPressed());
    }
}
