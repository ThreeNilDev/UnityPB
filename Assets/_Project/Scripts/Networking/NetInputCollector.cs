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

    [Tooltip("Optional. Held, scales the move input down to a walk. Keyboard only in effect -- a stick already walks by being pushed less far.")]
    [SerializeField] private InputActionReference walkAction;

    [Tooltip("What holding walk multiplies the move input by.")]
    [SerializeField] private float walkMultiplier = MoveTuning.WalkMultiplier;

    [SerializeField] private float mouseSensitivity = 0.1f;
    [SerializeField] private float stickTurnSpeed = 180f;

    // ---- touch ----
    //
    // Optional, and all five are left null on a desktop-only build. The HUD
    // that owns them is built at runtime by NetTouchHud, so these are
    // resolved in Start rather than serialised: a scene reference assigned
    // mid-build has serialised as null twice in this project already, and
    // there is nothing to inspect in a generated scene anyway.
    //
    // They are read through the same gate PlayerInputReader uses -- shown,
    // not merely present -- because a control nobody can see must not be
    // firing the gun.
    [Tooltip("Optional. The on-screen control overlay. Found at Start if left empty.")]
    [SerializeField] private NetTouchHud touchHud;

    [Tooltip("Optional. Found at Start if left empty. On touch its ability tiles are the ability buttons.")]
    [SerializeField] private NetPlayerHud playerHud;

    private TouchControls touchControls;
    private TouchMoveStick touchMove;
    private TouchLookArea touchLook;
    private TouchHoldButton touchFire;
    private TouchHoldButton touchJump;
    private TouchHoldButton touchCrouch;

    /// Whether the on-screen controls are up and therefore worth reading.
    private bool TouchLive => touchControls != null && touchControls.Shown;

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

    /// Start, not Awake: NetTouchHud builds its canvas and its widgets in its
    /// own Awake, and component Awake order is undefined, so asking for them
    /// then is a coin toss. Every Awake has run by Start.
    ///
    /// No HUD is not a warning. A desktop build has none and wants none, and
    /// the keyboard path below does not consult any of these.
    private void Start()
    {
        if (touchHud == null)
            touchHud = FindAnyObjectByType<NetTouchHud>();

        // Resolved before the early return below, because the ability tiles
        // are a separate HUD and one can exist without the other.
        //
        // Its buttons are deliberately *not* cached here. NetPlayerHud builds
        // them in its own Start, and the order two components' Starts run in is
        // undefined, so a cache taken here could be a cache of nothing. The
        // property is read per frame instead.
        if (playerHud == null)
            playerHud = FindAnyObjectByType<NetPlayerHud>();

        if (touchHud == null)
            return;

        touchControls = touchHud.Controls;
        touchMove = touchHud.Stick;
        touchLook = touchHud.LookArea;
        touchFire = touchHud.Fire;
        touchJump = touchHud.Jump;
        touchCrouch = touchHud.Crouch;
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

        // The touch drag arrives already in degrees and in the same
        // convention a mouse delta does, so it goes through the same flip
        // into NetInput's (pitch, yaw). Taken once a frame and only here:
        // TakeDelta empties the widget, so a second reader would get half a
        // swipe.
        if (TouchLive && touchLook != null)
        {
            Vector2 drag = touchLook.TakeDelta();
            lookSum += new Vector2(-drag.y, drag.x);
        }

        bool fire = attackAction != null && attackAction.action.IsPressed();
        bool crouch = crouchAction != null && crouchAction.action.IsPressed();

        Keyboard keyboard = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool jump = (keyboard != null && keyboard.spaceKey.isPressed) || (pad != null && pad.buttonSouth.isPressed);

        // Four slots, bound the same way TestArena's desktop scheme binds
        // them: the digits, and on a pad right shoulder / X / Y / d-pad up.
        // The keys are bound to a *slot* and never to a particular ability --
        // the loadout decides what each one is.
        //
        // Read straight off the devices, as the jump above already is, rather
        // than through four more InputActionReferences: these bodies are
        // spawned at runtime, so every serialised reference is one more thing
        // a builder has to wire and can silently fail to.
        bool ability1 = (keyboard != null && keyboard.digit1Key.isPressed) || (pad != null && pad.rightShoulder.isPressed);
        bool ability2 = (keyboard != null && keyboard.digit2Key.isPressed) || (pad != null && pad.buttonWest.isPressed);
        bool ability3 = (keyboard != null && keyboard.digit3Key.isPressed) || (pad != null && pad.buttonNorth.isPressed);
        bool ability4 = (keyboard != null && keyboard.digit4Key.isPressed) || (pad != null && pad.dpad.up.isPressed);

        // Same bindings as TestArena's SwapWeapon action, read straight off
        // the device for the reason the ability keys are: a body spawned at
        // runtime cannot hold a reference to an InputActionReference on a
        // prefab. If one of the two is ever rebound, the other has to move
        // with it -- there is nothing here that would notice.
        bool swap = (keyboard != null && keyboard.xKey.isPressed) || (pad != null && pad.dpad.down.isPressed);

        // The on-screen buttons report Held rather than a press edge, unlike
        // PlayerInputReader's reading of them. That is not an oversight: the
        // buttons here are a *level* on the wire and the edge is taken on the
        // far side, where NetPlayer asks WasPressed against the previous
        // tick's buttons. Sending an edge would mean sending it for exactly
        // one tick, and a tick whose input is lost or late would eat the jump.
        if (TouchLive)
        {
            if (touchFire != null)
                fire |= touchFire.Held;

            if (touchJump != null)
                jump |= touchJump.Held;

            if (touchCrouch != null)
                crouch |= touchCrouch.Held;

            // On touch the ability tile is the button. AbilitySlotTile also
            // latches the press into the loadout, which is what TestArena
            // wants and is a no-op here -- the networked loadout is driven
            // from the tick and its FixedUpdate never runs. So the press
            // travels as a button on the input instead, like every other.
            TouchHoldButton[] slots = playerHud != null ? playerHud.Buttons : null;
            if (slots != null)
            {
                if (slots.Length > 0 && slots[0] != null) ability1 |= slots[0].Held;
                if (slots.Length > 1 && slots[1] != null) ability2 |= slots[1].Held;
                if (slots.Length > 2 && slots[2] != null) ability3 |= slots[2].Held;
                if (slots.Length > 3 && slots[3] != null) ability4 |= slots[3].Held;
            }

            // The weapon tile, same arrangement as the ability tiles: the
            // tile draws, and a TouchHoldButton on it is what travels.
            if (playerHud != null && playerHud.WeaponButton != null)
                swap |= playerHud.WeaponButton.Held;
        }

        Hold(NetButton.Fire, fire);
        Hold(NetButton.Crouch, crouch);
        Hold(NetButton.Jump, jump);
        Hold(NetButton.Ability1, ability1);
        Hold(NetButton.Ability2, ability2);
        Hold(NetButton.Ability3, ability3);
        Hold(NetButton.Ability4, ability4);
        Hold(NetButton.SwapWeapon, swap);
    }

    /// Called by the launcher from OnInput, once per tick.
    public NetInput Take()
    {
        var input = new NetInput();
        if (Active)
        {
            // Read at tick time rather than latched over the frames, because a
            // stick is a level and not an event: the tick wants where the
            // thumb is now, not the furthest it got since the last one.
            Vector2 move = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
            if (TouchLive && touchMove != null)
                move += touchMove.Value;

            // The walk is applied HERE, on the sender, and not on the host,
            // because the host has no way to ask whether this player is
            // holding a key. It arrives as a shorter Move vector, which is
            // what a half-pushed stick has always sent -- so this needs no
            // bit, no field and no protocol bump, and it re-simulates
            // identically because the tick carries the finished number.
            bool walking = walkAction != null && walkAction.action.IsPressed();
            input.Move = Vector2.ClampMagnitude(move, 1f)
                * (walking ? walkMultiplier : 1f);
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
