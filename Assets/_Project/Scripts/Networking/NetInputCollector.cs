#if UNITYPB_FUSION
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

/*
 * Reads the local player's devices every frame and hands Fusion one NetInput
 * per tick.
 *
 * Frames and ticks don't line up: several frames can pass per tick, or none.
 * So look is summed over the frames, and a button counts as held if it was
 * held in any of them, otherwise a quick click between two ticks is lost.
 * Both reset once the tick has taken them.
 */
public class NetInputCollector : MonoBehaviour
{
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference lookAction;
    [SerializeField] private InputActionReference attackAction;
    [SerializeField] private InputActionReference crouchAction;

    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float stickTurnSpeed = 180f;

    private Vector2 lookSum;
    private NetworkButtons heldSinceTick;

    /// Off until the local player is in the game, so menu clicks don't fire.
    public bool Active { get; set; }

    private void OnEnable()
    {
        Enable(moveAction);
        Enable(lookAction);
        Enable(attackAction);
        Enable(crouchAction);
    }

    private void OnDisable()
    {
        Disable(moveAction);
        Disable(lookAction);
        Disable(attackAction);
        Disable(crouchAction);
    }

    private void Update()
    {
        if (!Active)
            return;

        if (lookAction != null)
        {
            Vector2 raw = lookAction.action.ReadValue<Vector2>();
            bool fromPointer = lookAction.action.activeControl?.device is Pointer;
            Vector2 degrees = fromPointer ? raw * mouseSensitivity : raw * stickTurnSpeed * Time.deltaTime;

            // Mouse up is +y but pitch up is negative.
            lookSum += new Vector2(-degrees.y, degrees.x);
        }

        Hold(NetButton.Fire, attackAction != null && attackAction.action.IsPressed());
        Hold(NetButton.Crouch, crouchAction != null && crouchAction.action.IsPressed());

        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;
        Hold(NetButton.Jump, (keyboard != null && keyboard.spaceKey.isPressed) || (pad != null && pad.buttonSouth.isPressed));
        Hold(NetButton.Ability, (keyboard != null && keyboard.qKey.isPressed) || (pad != null && pad.leftShoulder.isPressed));
    }

    /// Called by the launcher from OnInput, once per tick.
    public NetInput Take()
    {
        var input = new NetInput();
        if (Active)
        {
            input.Move = moveAction != null ? Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f) : Vector2.zero;
            input.LookDelta = lookSum;
            input.Buttons = heldSinceTick;

            // Where this player is actually pointing, as an absolute, so the
            // host does not have to reconstruct it by summing deltas. See
            // NetInput.Aim: the sums drift apart and the drift never heals,
            // which cost a client most of its hits.
            //
            // Read from the local body rather than tracked here, because the
            // KCC is what clamps the pitch -- a copy kept in the collector
            // would be the aim the player asked for and not the one they got.
            if (NetPlayer.Local != null)
                input.Aim = NetPlayer.Local.LookRotation;
        }

        lookSum = Vector2.zero;
        heldSinceTick = default;
        return input;
    }

    private void Hold(NetButton button, bool held)
    {
        if (held)
            heldSinceTick.Set(button, true);
    }

    private static void Enable(InputActionReference a)
    {
        if (a != null)
            a.action.Enable();
    }

    private static void Disable(InputActionReference a)
    {
        if (a != null)
            a.action.Disable();
    }
}
#endif
