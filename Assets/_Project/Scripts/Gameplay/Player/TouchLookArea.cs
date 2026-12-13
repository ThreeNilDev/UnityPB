using UnityEngine;
using UnityEngine.EventSystems;

/*
 * The drag surface that aims the body on touch. A transparent full-height
 * Image over the right half of the screen; the finger's movement across it is
 * the look.
 *
 * It *reports* a delta rather than applying one, which is the whole point of
 * this file and was not always so. It used to hold a PlayerLook and call
 * AddLook straight from OnDrag, which was wrong twice over:
 *
 *  - PlayerLook does not exist on a networked body. NetPlayer aims through
 *    Simple KCC and the look has to be summed into the tick's input, so a
 *    widget that pushes into a specific component cannot be reused there, and
 *    the networked arena had no way to aim on a phone at all.
 *  - Pushing from a pointer event sidesteps the latch. Input lands whenever
 *    uGUI gets round to processing it, which does not line up with the fixed
 *    step; everything else on the HUD therefore reports a value and lets the
 *    reader pull it on its own schedule. See PlayerInputReader on why presses
 *    are latched rather than acted on.
 *
 * The units are degrees, in the same convention a mouse delta arrives in: x is
 * yaw, y is screen-up, and whoever consumes it decides which way pitch goes.
 * That is what lets PlayerInputReader add it beside the mouse and
 * NetInputCollector flip it into NetInput's (pitch, yaw) without either of
 * them knowing about the other.
 *
 * One finger aims, and the others are ignored. uGUI calls OnDrag once per
 * dragging pointer, so summing them all turns the body at a multiple of the
 * intended rate -- two thumbs on this surface is double speed, which is a real
 * thing to do by accident on a phone and impossible to do with a mouse.
 */
public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Tooltip("Degrees of rotation for a drag the full height of the screen. Resolution-independent on purpose: the same swipe turns the same amount on any phone.")]
    [SerializeField] private float degreesPerScreenHeight = 180f;

    private Vector2 pending;
    private int lastDragFrame = -1;
    private int pointer = NoPointer;

    // No real pointer id can collide with this. Mouse buttons are negative
    // and touches count up from zero.
    private const int NoPointer = int.MinValue;

    /// The surface claims the first finger to land on it and keeps it until
    /// that finger lifts, so a second touch neither steals the aim nor adds
    /// its own movement to it.
    public void OnPointerDown(PointerEventData eventData)
    {
        if (pointer == NoPointer)
            pointer = eventData.pointerId;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == pointer)
            pointer = NoPointer;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (Screen.height <= 0 || eventData.pointerId != pointer)
            return;

        // A drag after a gap starts clean. Anything still sitting here was not
        // taken, which means nobody was reading -- a menu was open, or the
        // controls were hidden -- and delivering it now would snap the aim
        // round by however far the finger travelled while the body was inert.
        if (Time.frameCount - lastDragFrame > 1)
            pending = Vector2.zero;

        lastDragFrame = Time.frameCount;
        pending += eventData.delta / Screen.height * degreesPerScreenHeight;
    }

    /// The drag since the last call, in degrees, and clears it.
    ///
    /// Exactly one reader, once a frame: taking it empties it, so two readers
    /// would each get part of the swipe. A delta older than a frame is dropped
    /// rather than handed over, for the reason in OnDrag.
    public Vector2 TakeDelta()
    {
        Vector2 taken = Time.frameCount - lastDragFrame <= 1 ? pending : Vector2.zero;
        pending = Vector2.zero;
        return taken;
    }

    /// Hiding the controls drops the drag in progress, the same way
    /// TouchHoldButton drops its held state, so nothing is left part-applied.
    private void OnDisable()
    {
        pending = Vector2.zero;
        lastDragFrame = -1;
        pointer = NoPointer;
    }
}
