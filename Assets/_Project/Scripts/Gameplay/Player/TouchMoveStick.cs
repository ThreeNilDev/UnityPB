using UnityEngine;
using UnityEngine.EventSystems;

/*
 * An on-screen thumb stick for touch movement, the counterpart to
 * TouchLookArea.
 *
 * The stick plants itself wherever the finger lands inside this rect rather
 * than sitting at a fixed spot: on a phone the thumb arrives where it
 * arrives, and a fixed stick means looking down to find it. The value is the
 * drag offset over `radius`, clamped to it, so this reads as a stick held at
 * a deflection rather than as a swipe, and it returns to zero on release.
 *
 * PlayerInputReader adds this to the Move action rather than replacing it, so
 * a keyboard and a touch stick can both be live at once in the editor.
 *
 * It belongs to one finger at a time. uGUI delivers pointer events per
 * pointer, so without that the stick replants its origin under a second touch
 * while the first is still held -- and the first thumb's next drag is then
 * measured from the new origin, which can snap the value from a gentle
 * deflection to full tilt in one frame with the thumb never having moved. The
 * rect is half the screen, so a palm or a missed reach for crouch is enough
 * to do it. A mouse is a single pointer, which is why none of this is
 * reachable on a desktop.
 */
[RequireComponent(typeof(RectTransform))]
public class TouchMoveStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Tooltip("Optional. Shown under the finger while held, hidden on release.")]
    [SerializeField] private RectTransform handle;

    [Tooltip("Pixels of drag that count as full deflection.")]
    [SerializeField] private float radius = 110f;

    private RectTransform area;
    private Vector2 origin;
    private bool held;
    private int pointer = NoPointer;

    // No real pointer id can collide with this. Mouse buttons are negative
    // and touches count up from zero.
    private const int NoPointer = int.MinValue;

    /// Zero when nothing is held. Magnitude never exceeds 1.
    public Vector2 Value { get; private set; }

    private void Awake() => area = (RectTransform)transform;

    public void OnPointerDown(PointerEventData e)
    {
        // First finger wins, and keeps the stick until it lifts.
        if (held)
            return;

        if (!Local(e, out origin))
            return;

        held = true;
        pointer = e.pointerId;
        Value = Vector2.zero;

        if (handle == null)
            return;
        handle.gameObject.SetActive(true);
        handle.anchoredPosition = origin;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!held || e.pointerId != pointer || !Local(e, out Vector2 local))
            return;

        Vector2 offset = Vector2.ClampMagnitude(local - origin, radius);
        Value = offset / radius;

        if (handle != null)
            handle.anchoredPosition = origin + offset;
    }

    public void OnPointerUp(PointerEventData e)
    {
        // A second finger lifting is not this stick being let go.
        if (e.pointerId != pointer)
            return;

        Release();
    }

    // A disabled stick must not leave the player walking into a wall.
    private void OnDisable() => Release();

    private void Release()
    {
        held = false;
        pointer = NoPointer;
        Value = Vector2.zero;

        if (handle != null)
            handle.gameObject.SetActive(false);
    }

    private bool Local(PointerEventData e, out Vector2 local) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, e.position, e.pressEventCamera, out local);
}
