using UnityEngine;
using UnityEngine.InputSystem;

/*
 * Decides whether the on-screen touch controls belong on screen at all, and
 * switches them off when they do not.
 *
 * The stick, look area, fire button and crouch button exist for mobile, but
 * they are ordinary uGUI objects, so on desktop they were drawn over the game
 * and — worse — ate mouse clicks.
 *
 * They are listed here rather than parented under one object, which would be
 * the obvious way to do it, because their order among the canvas's children
 * is load-bearing. The stick and look area have to sit below the cover markers
 * so a marker tap wins the raycast, and the fire and crouch buttons have to
 * sit above them so a marker drifting into the corner cannot steal the
 * trigger. uGUI picks the later sibling, so the markers belong in the middle
 * of that stack, and a single parent would force the four to be contiguous.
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
        /// On only where there is a touchscreen.
        Auto,
        Always,
        Never,
    }

    [Tooltip("Auto shows the on-screen controls only when a touchscreen exists.")]
    [SerializeField]
    private Mode mode = Mode.Auto;

    [Tooltip("The on-screen controls, switched off together when they are not wanted.")]
    [SerializeField]
    private GameObject[] controls = new GameObject[0];

    /// Whether the on-screen controls are live. Resolved in Awake, so other
    /// components can safely read it from their own OnEnable.
    public bool Active { get; private set; }

    private void Awake()
    {
        Active = mode switch
        {
            Mode.Always => true,
            Mode.Never => false,
            _ => UnityEngine.Device.Application.isMobilePlatform || Touchscreen.current != null,
        };

        if (Active)
            return;

        // Deactivated rather than merely made transparent: an inactive object
        // raycasts nothing, so a stray click on desktop cannot land on a
        // button that was never meant to be on screen. The hold buttons drop
        // their held state in OnDisable, so nothing is left stuck down.
        for (int i = 0; i < controls.Length; i++)
        {
            if (controls[i] != null)
                controls[i].SetActive(false);
        }
    }
}
