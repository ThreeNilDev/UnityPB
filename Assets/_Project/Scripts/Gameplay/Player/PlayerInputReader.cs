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

    [Tooltip("Hold to show cover markers and pick one by aim. Desktop and pad only; touch taps the markers instead.")]
    [SerializeField]
    private InputActionReference coverSelectAction;

    [Tooltip("Jump. Optional, so an older prefab without it still runs; a warning says so.")]
    [SerializeField]
    private InputActionReference jumpAction;

    [Tooltip("Ability slots, in order. One action per slot; the loadout decides what each one is.")]
    [SerializeField]
    private InputActionReference[] abilityActions = new InputActionReference[4];

    [Tooltip("Optional. The body's abilities. Without one the ability keys do nothing.")]
    [SerializeField]
    private AbilityLoadout abilities;

    [Tooltip("Optional. Cycles the held weapon. Without it there is no way to change weapon, which is how this behaved until the katana.")]
    [SerializeField]
    private InputActionReference swapWeaponAction;

    [Tooltip("Optional. What the body is carrying. Without one the swap key does nothing.")]
    [SerializeField]
    private WeaponSlots weapons;

    [Tooltip("Optional. The on-screen control overlay, which decides whether this reads touch at all.")]
    [SerializeField]
    private TouchControls touchControls;

    [Tooltip("Optional. On-screen stick for touch; added to the Move action rather than replacing it.")]
    [SerializeField]
    private TouchMoveStick touchMove;

    [Tooltip("Optional. On-screen fire button for touch; ORed with the Attack action.")]
    [SerializeField]
    private TouchHoldButton touchFire;

    [Tooltip("Optional. On-screen crouch button for touch; ORed with the Crouch action.")]
    [SerializeField]
    private TouchHoldButton touchCrouch;

    [Tooltip("Optional. On-screen jump button for touch; ORed with the Jump action.")]
    [SerializeField]
    private TouchHoldButton touchJump;

    [Tooltip("Optional. On-screen look surface for touch; its drag is added to the Look action. Pulled here rather than pushed by the widget, so it lands with the rest of the frame's input.")]
    [SerializeField]
    private TouchLookArea touchLook;

    [SerializeField]
    private InputActionReference crouchAction;

    [Tooltip("Optional. Held, scales the move input down to a walk. Keyboard only in effect -- a stick already walks by being pushed less far.")]
    [SerializeField]
    private InputActionReference walkAction;

    [Tooltip("What holding walk multiplies the move input by.")]
    [SerializeField]
    private float walkMultiplier = MoveTuning.WalkMultiplier;

    /// Whether touch is the input model. Read once, in OnEnable, because the
    /// cursor mode and the way cover is picked both hang off it and they must
    /// agree with each other for the whole session.
    private bool touchDevice;

    /// Whether the on-screen controls are on screen right now, which the debug
    /// menu can change mid-session. A control nobody can see must not still be
    /// firing the gun, so the touch inputs are read only while this is true —
    /// but hiding them does not change how cover is picked.
    private bool TouchLive => touchControls != null && touchControls.Shown;

    /// Set when a cover choice has already been taken for the current hold, so
    /// that clicking to confirm and then releasing the key does not send the
    /// player to the same cover twice.
    private bool coverCommitted;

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
        if (coverSelectAction != null)
            coverSelectAction.action.Enable();
        if (jumpAction != null)
            jumpAction.action.Enable();
        if (swapWeaponAction != null)
            swapWeaponAction.action.Enable();
        EnableAbilityActions(true);

        touchDevice = touchControls != null && touchControls.IsTouchDevice;

        // Mouse look captures the cursor, so there is no pointer left to click
        // anything with. That is fine on desktop and fatal on touch, where the
        // pointer is the only input there is.
        if (!touchDevice)
            Cursor.lockState = CursorLockMode.Locked;

        if (coverMarkers != null)
        {
            coverMarkers.CoverSelected += stateMachine.RequestCover;
            coverMarkers.SetMode(touchDevice ? CoverMarkerMode.Tap : CoverMarkerMode.Aim);
        }

        if (!touchDevice && coverSelectAction == null)
        {
            Debug.LogWarning(
                $"{name}: no coverSelectAction assigned, so there is no way to call cover with a keyboard or pad.",
                this);
        }

        if (jumpAction == null && touchJump == null)
        {
            Debug.LogWarning(
                $"{name}: no jumpAction and no touchJump, so this body cannot jump. Rebuild the test arena.",
                this);
        }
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
        if (coverSelectAction != null)
            coverSelectAction.action.Disable();
        if (jumpAction != null)
            jumpAction.action.Disable();
        if (swapWeaponAction != null)
            swapWeaponAction.action.Disable();
        EnableAbilityActions(false);

        // Let go of everything on the way out. Nothing else zeroes these, so
        // a reader disabled mid-stride left the body walking and possibly
        // firing — which the catalogue menu makes obvious, because opening it
        // is exactly that. A round end disabling the reader had the same bug,
        // more quietly.
        //
        // The stance is deliberately left alone: it is a state the body is
        // in, not an intent it is expressing, and standing up unasked while
        // someone reads a menu would be both surprising and refusable for
        // want of headroom.
        if (stateMachine != null)
        {
            stateMachine.SetMoveIntent(Vector2.zero);
            stateMachine.SetFireIntent(false);
            stateMachine.SetJumpButton(false, false);
        }

        Cursor.lockState = CursorLockMode.None;
        coverCommitted = false;

        if (coverMarkers != null)
        {
            // Do not leave the markers hanging on screen because the player
            // was disabled mid-hold, at a round end say. Tap mode wants them
            // up all the time; Aim mode only while the key is down.
            coverMarkers.SetVisible(touchDevice);
            coverMarkers.CoverSelected -= stateMachine.RequestCover;
        }
    }

    /// What to multiply the stick by, so a walk is a smaller push rather
    /// than a second speed somewhere downstream.
    ///
    /// **Walking is a keyboard problem and nothing else**, which is what
    /// keeps this to one line in two files instead of a feature. The move
    /// input has always been analogue -- PlayerMovement clamps its magnitude
    /// to 1 and never normalises it -- so a half-pushed stick has always
    /// walked, on a pad and under a thumb alike. WASD is the one device that
    /// cannot ask for less than everything.
    ///
    /// Which is why there is no new button on the wire and no protocol bump:
    /// NetInput.Move is a plain Vector2 and a shorter one already means
    /// exactly this. A peer that has never heard of the walk key reads a
    /// walking player perfectly; it simply cannot walk itself.
    private float WalkScale()
    {
        return walkAction != null && walkAction.action.IsPressed() ? walkMultiplier : 1f;
    }

    private void Update()
    {
        if (moveAction == null || lookAction == null || attackAction == null || crouchAction == null)
            return;

        Vector2 move = moveAction.action.ReadValue<Vector2>();
        if (TouchLive && touchMove != null)
            move = Vector2.ClampMagnitude(move + touchMove.Value, 1f);
        stateMachine.SetMoveIntent(move * WalkScale());

        bool selectingCover = UpdateCoverSelection();

        // Firing is suppressed for the whole hold, because the click that
        // confirms a cover choice is the same click that shoots. Without this
        // the player empties a magazine into the wall every time they pick
        // cover, which is exactly what happened before.
        bool fire = attackAction.action.IsPressed() && !selectingCover;
        if (TouchLive && touchFire != null)
            fire |= touchFire.Held;
        stateMachine.SetFireIntent(fire);

        Vector2 lookInput = lookAction.action.ReadValue<Vector2>();
        bool fromPointer = lookAction.action.activeControl?.device is Pointer;

        Vector2 lookDelta = fromPointer
            ? lookInput * mouseSensitivity
            : lookInput * stickTurnSpeed * Time.deltaTime;

        // The touch drag arrives already in degrees, in the same convention,
        // so it simply adds -- a finger and a mouse can both be moving and
        // neither cancels the other.
        if (TouchLive && touchLook != null)
            lookDelta += touchLook.TakeDelta();

        look.AddLook(lookDelta);

        bool crouchDown = crouchAction.action.WasPressedThisFrame();
        bool crouchHeld = crouchAction.action.IsPressed();
        if (TouchLive && touchCrouch != null)
        {
            crouchDown |= touchCrouch.PressedThisFrame;
            crouchHeld |= touchCrouch.Held;
        }
        stateMachine.SetStanceButton(crouchDown, crouchHeld);

        // Edge, not hold: holding the button must not bounce the player off
        // the ground over and over. PlayerMovement buffers the press, so one
        // read per frame is enough even though it lands before the jump can
        // be used.
        bool jump = jumpAction != null && jumpAction.action.WasPressedThisFrame();
        if (TouchLive && touchJump != null)
            jump |= touchJump.PressedThisFrame;

        // And the level as well as the edge, because the jump height is
        // variable: letting go early cuts the rise short. On touch the button
        // reports a minimum hold of its own, so a tap still buys the whole
        // rise -- the gate is there and not here, which is what keeps one jump
        // rule rather than one per device.
        bool jumpHeld = jumpAction != null && jumpAction.action.IsPressed();
        if (TouchLive && touchJump != null)
            jumpHeld |= touchJump.Held;

        stateMachine.SetJumpButton(jump, jumpHeld);

        // Abilities are latched into the loadout rather than acted on here,
        // because they are simulated on the fixed step and a press landing
        // between two steps would otherwise be lost. The movement input goes
        // with them: "the direction you are moving" is the direction being
        // asked for this frame, not one measured afterwards.
        if (abilities != null && abilityActions != null)
        {
            abilities.SetMoveInput(move);

            for (int i = 0; i < abilityActions.Length; i++)
            {
                InputActionReference slot = abilityActions[i];
                if (slot != null && slot.action.WasPressedThisFrame())
                    abilities.RequestActivate(i);
            }
        }

        // The press edge, not the hold, like jump and the ability keys. A
        // weapon swap held down is still one swap.
        //
        // Offline this component IS the authority on which weapon is out, so
        // it calls Swap directly. Over the wire the equivalent press becomes
        // a bit in NetInput and the host decides -- see NetInputCollector and
        // NetPlayer. This file never runs on a networked body.
        if (weapons != null && swapWeaponAction != null
            && swapWeaponAction.action.WasPressedThisFrame())
            weapons.Swap();
    }

    private void EnableAbilityActions(bool enable)
    {
        if (abilityActions == null)
            return;

        for (int i = 0; i < abilityActions.Length; i++)
        {
            InputActionReference slot = abilityActions[i];
            if (slot == null || slot.action == null)
                continue;

            if (enable)
                slot.action.Enable();
            else
                slot.action.Disable();
        }
    }

    /// Hold the cover key to bring the markers up and aim at one; click or let
    /// go to run to it. A quick tap therefore means "take the cover I am
    /// looking at", and a long hold means "let me look around first", without
    /// needing two separate controls for the two intentions.
    ///
    /// Returns whether the key is down, which the caller needs in order to
    /// suppress the trigger.
    private bool UpdateCoverSelection()
    {
        if (touchDevice || coverSelectAction == null || coverMarkers == null)
            return false;

        InputAction select = coverSelectAction.action;
        bool held = select.IsPressed();
        coverMarkers.SetVisible(held);

        if (select.WasPressedThisFrame())
            coverCommitted = false;

        if (held && !coverCommitted && attackAction.action.WasPressedThisFrame())
            coverCommitted = coverMarkers.CommitHighlighted();

        if (select.WasReleasedThisFrame() && !coverCommitted)
            coverMarkers.CommitHighlighted();

        return held;
    }
}
