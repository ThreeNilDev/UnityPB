using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/*
 * A press-and-hold on-screen button.
 *
 * Unity's Button raises onClick on release, which is no use for firing: the
 * marker fires for as long as the attack input is held, so what is wanted is
 * the held state and not a click. This reads as held from pointer down until
 * pointer up, including when the finger slides off the button, because
 * lifting the finger is the only thing that should stop a burst.
 *
 * Generic on purpose: crouch and, later, abilities want the same thing.
 *
 * It is held by one finger. uGUI reports every pointer, so without that a
 * second finger landing on the button and then lifting would release it while
 * the first finger is still down -- the burst stops with the trigger
 * apparently still held.
 */
public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("Optional. Tinted while held, so a touch gets some feedback.")]
    [SerializeField] private Graphic tint;

    [SerializeField] private Color heldColour = new Color(1f, 1f, 1f, 0.65f);

    [Tooltip("The least time a tap reports itself held for, in seconds. 0 means the finger decides, which is what fire and crouch want. Jump sets it, because a variable jump height measured from how long the button is held is unreachable with a screen button otherwise -- see MoveTuning.TouchJumpHold.")]
    [SerializeField] private float minimumHold;

    private Color idleColour = Color.white;
    private int pressedFrame = -1;
    private int pointer = NoPointer;
    private bool pressed;
    private float holdUntil;

    // No real pointer id can collide with this. Mouse buttons are negative
    // and touches count up from zero.
    private const int NoPointer = int.MinValue;

    /// Held by a finger, or still inside the minimum hold a tap bought.
    ///
    /// Unscaled time, unlike the rest of the project: this is input rather
    /// than simulation, and nothing here should ever depend on a timescale if
    /// one is introduced. Nothing changes timescale today.
    public bool Held => pressed || Time.unscaledTime < holdUntil;

    /// The press edge, for callers that want the moment and not the state.
    /// Compared by frame rather than cleared by a consumer, so the order the
    /// EventSystem and the reader run in only ever costs a frame.
    public bool PressedThisFrame => pressedFrame == Time.frameCount;

    private void Awake()
    {
        if (tint != null)
            idleColour = tint.color;
    }

    public void OnPointerDown(PointerEventData e)
    {
        // Already held by another finger; this one changes nothing.
        if (Held)
            return;

        pressed = true;
        holdUntil = Time.unscaledTime + minimumHold;
        pointer = e.pointerId;
        pressedFrame = Time.frameCount;
        if (tint != null)
            tint.color = heldColour;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != pointer)
            return;

        Release();
    }

    // Never leave the trigger stuck down because the button was switched off.
    // This one also throws away the minimum hold, which Release deliberately
    // keeps: a button that is switched off mid-tap must report nothing at all,
    // where a finger lifting mid-tap is the case the minimum exists for.
    private void OnDisable()
    {
        Release();
        holdUntil = 0f;
    }

    private void Release()
    {
        pressed = false;
        pointer = NoPointer;

        // The tint follows the finger, not Held: a button that still reads as
        // held because of the minimum should still LOOK released, or a tap
        // leaves it lit for a third of a second after the finger has gone.
        if (tint != null)
            tint.color = idleColour;
    }
}
