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

    /// Zero when nothing is held. Magnitude never exceeds 1.
    public Vector2 Value { get; private set; }

    private void Awake() => area = (RectTransform)transform;

    public void OnPointerDown(PointerEventData e)
    {
        if (!Local(e, out origin))
            return;

        held = true;
        Value = Vector2.zero;

        if (handle == null)
            return;
        handle.gameObject.SetActive(true);
        handle.anchoredPosition = origin;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!held || !Local(e, out Vector2 local))
            return;

        Vector2 offset = Vector2.ClampMagnitude(local - origin, radius);
        Value = offset / radius;

        if (handle != null)
            handle.anchoredPosition = origin + offset;
    }

    public void OnPointerUp(PointerEventData e) => Release();

    // A disabled stick must not leave the player walking into a wall.
    private void OnDisable() => Release();

    private void Release()
    {
        held = false;
        Value = Vector2.zero;

        if (handle != null)
            handle.gameObject.SetActive(false);
    }

    private bool Local(PointerEventData e, out Vector2 local) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, e.position, e.pressEventCamera, out local);
}
