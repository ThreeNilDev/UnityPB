using UnityEngine;
using UnityEngine.InputSystem;

/*
 * Decides whether the on-screen touch controls belong on screen, and switches
 * them off when they do not.
 *
 * The stick, look area, fire button and crouch button exist for mobile, but
 * they are ordinary uGUI objects, so on desktop they were drawn over the game
 * and — worse — ate mouse clicks.
 *
 * Two separate questions, which is why there are two properties:
 *
 *  - IsTouchDevice is the *input model*. It decides whether cover is picked by
 *    tapping a marker or by aiming at one, and whether the cursor is captured
 *    for mouse look. It is resolved once, in Awake, and never changes, because
 *    half the game branching on it mid-session would be chaos.
 *  - Shown is just *visibility*, and can be toggled at any time from the
 *    Touch tab of the debug menu. Hiding the controls stops them being read,
 *    since a control nobody can see must not still be firing the gun, but it
 *    does not change how cover is picked.
 *
 * The controls are listed here rather than parented under one object, which
 * would be the obvious way to do it, because their order among the canvas's
 * children is load-bearing. The stick and look area have to sit below the
 * cover markers so a marker tap wins the raycast, and the fire and crouch
 * buttons have to sit above them so a marker drifting into the corner cannot
 * steal the trigger. uGUI picks the later sibling, so the markers belong in
 * the middle of that stack, and a single parent would force the four to be
 * contiguous.
 *
 * Auto asks whether a finger can arrive, which is two questions. The platform
 * check comes from UnityEngine.Device rather than UnityEngine, so the Device
 * Simulator answers it as the simulated phone would and the controls show up
 * there without needing a build. The touchscreen check then covers a build on
 * hardware that takes touch without being a phone. A desktop with a
 * touchscreen gets the overlay too, which is wrong but harmless; set the mode
 * explicitly if that ever matters.
 */
public class TouchControls : MonoBehaviour
{
    public enum Mode
    {
        /// On only where a finger could actually arrive.
        Auto,
        Always,
        Never,
    }

    [Tooltip("Auto uses touch controls only on a touch device. Always and Never override that.")]
    [SerializeField]
    private Mode mode = Mode.Auto;

    [Tooltip("The on-screen controls, switched on and off together.")]
    [SerializeField]
    private GameObject[] controls = new GameObject[0];

    /// Whether touch is the input model. Resolved in Awake and fixed after
    /// that, so other components can read it from their own OnEnable.
    public bool IsTouchDevice { get; private set; }

    /// Whether the on-screen controls are currently on screen. Starts equal to
    /// IsTouchDevice and can be toggled at runtime.
    public bool Shown { get; private set; }

    private void Awake()
    {
        IsTouchDevice = mode switch
        {
            Mode.Always => true,
            Mode.Never => false,
            _ => UnityEngine.Device.Application.isMobilePlatform || Touchscreen.current != null,
        };

        SetShown(IsTouchDevice);
    }

    public void ToggleShown() => SetShown(!Shown);

    public void SetShown(bool value)
    {
        Shown = value;

        // Deactivated rather than merely made transparent. An inactive object
        // raycasts nothing, so a stray click cannot land on a button that is
        // not meant to be on screen, and the hold buttons drop their held
        // state in OnDisable, so nothing is left stuck down.
        for (int i = 0; i < controls.Length; i++)
        {
            if (controls[i] != null)
                controls[i].SetActive(value);
        }
    }
}
