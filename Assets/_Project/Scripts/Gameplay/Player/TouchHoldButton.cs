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

    private Color idleColour = Color.white;
    private int pressedFrame = -1;
    private int pointer = NoPointer;

    // No real pointer id can collide with this. Mouse buttons are negative
    // and touches count up from zero.
    private const int NoPointer = int.MinValue;

    public bool Held { get; private set; }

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

        Held = true;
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
    private void OnDisable() => Release();

    private void Release()
    {
        Held = false;
        pointer = NoPointer;
        if (tint != null)
            tint.color = idleColour;
    }
}
