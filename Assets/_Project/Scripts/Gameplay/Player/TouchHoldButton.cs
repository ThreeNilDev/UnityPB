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
 */
public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [Tooltip("Optional. Tinted while held, so a touch gets some feedback.")]
    [SerializeField] private Graphic tint;

    [SerializeField] private Color heldColour = new Color(1f, 1f, 1f, 0.65f);

    private Color idleColour = Color.white;
    private int pressedFrame = -1;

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
        Held = true;
        pressedFrame = Time.frameCount;
        if (tint != null)
            tint.color = heldColour;
    }

    public void OnPointerUp(PointerEventData e) => Release();

    // Never leave the trigger stuck down because the button was switched off.
    private void OnDisable() => Release();

    private void Release()
    {
        Held = false;
        if (tint != null)
            tint.color = idleColour;
    }
}
