using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/*
 * What you are holding, bottom-right of the HUD, and on touch the button that
 * changes it.
 *
 * Added 2026-12-29 with the katana. Chris, on how to swap: "i wonder if we
 * should do the same as shadowrun as it looks like a button in their UI".
 *
 * **It is a readout on every device and a control only on touch**, which is
 * exactly the bargain AbilitySlotTile already struck, and for the same reason:
 * on desktop the cursor is captured while you play, so nothing on the HUD can
 * be clicked, and the key is the control. On a phone there is no key, so the
 * tile has to be the button or there is no way to swap at all.
 *
 * That is also why this is not in TouchControls' list. Everything in that list
 * is deactivated outright on a desktop, and this still has to be legible
 * there -- only its raycasting follows the input model. One more exception to
 * the rule that every on-screen control lives in that list, and the same one.
 *
 * Bottom-right because that is where the source puts the weapon, and here it
 * is the one corner that argument survives: the HUD reference moved essence
 * to the top-left and the round clock to the top-centre to keep clear of
 * fire and jump, but those sit at the very bottom edge, and this is a strip
 * above them rather than a thumb-sized target competing for the same place.
 *
 * It redraws on WeaponSlots.Changed rather than every frame, because setting
 * text rebuilds the mesh and the held weapon changes about once a minute.
 */
public class WeaponTile : MonoBehaviour, IPointerDownHandler
{
    [Tooltip("What the body is carrying. Bound at runtime over the wire, where the body is spawned and a scene object cannot reference it.")]
    [SerializeField]
    private WeaponSlots slots;

    [SerializeField, Required]
    private Image tile;

    [Tooltip("Optional. The weapon's name.")]
    [SerializeField]
    private TextMeshProUGUI nameLabel;

    [Tooltip("Optional. Which key swaps. Hidden on touch, where the tile is the button and a key name would be naming a control the player has not got.")]
    [SerializeField]
    private TextMeshProUGUI keyLabel;

    [Tooltip("Optional. One mark per carried weapon, lit for the one in hand. How many you have is worth saying even when their names are not on screen.")]
    [SerializeField]
    private Image[] slotMarks;

    [Tooltip("Optional. Decides whether this tile takes taps; without one it never does.")]
    [SerializeField]
    private TouchControls touchControls;

    [Header("Colours")]
    [SerializeField]
    private Color held = new Color(1f, 0.72f, 0.26f, 0.5f);

    [SerializeField]
    private Color empty = new Color(1f, 1f, 1f, 0.06f);

    [SerializeField]
    private Color markOn = new Color(1f, 0.72f, 0.26f, 0.95f);

    [SerializeField]
    private Color markOff = new Color(0.78f, 0.84f, 0.92f, 0.22f);

    [SerializeField]
    private Color nameHeld = new Color(1f, 0.88f, 0.72f, 0.92f);

    /// Mirrors AbilitySlotTile.TouchLive, and must: a control nobody can see
    /// must not still be swapping weapons.
    private bool TouchLive =>
        touchControls != null && touchControls.IsTouchDevice && touchControls.Shown;

    /// Point this at a body. Used over the wire, where NetPlayerHud builds the
    /// HUD and finds the local body itself.
    public void Bind(WeaponSlots owner)
    {
        if (slots != null)
            slots.Changed -= Draw;

        slots = owner;

        if (slots != null && isActiveAndEnabled)
            slots.Changed += Draw;

        Draw();
    }

    private void OnEnable()
    {
        if (slots != null)
            slots.Changed += Draw;

        // In Start, not here, for the key label: TouchControls resolves the
        // input model in its own Awake and component order is undefined, which
        // is the trap AbilitySlotTile records.
        Draw();
    }

    private void OnDisable()
    {
        if (slots != null)
            slots.Changed -= Draw;
    }

    private void Start()
    {
        if (keyLabel != null && TouchLive)
            keyLabel.gameObject.SetActive(false);

        Draw();
    }

    private void Draw()
    {
        WeaponData weapon = slots != null ? slots.Current : null;

        if (tile != null)
            tile.color = weapon != null ? held : empty;

        if (nameLabel != null)
        {
            string text = weapon != null ? weapon.name.ToUpperInvariant() : "—";
            if (nameLabel.text != text)
                nameLabel.text = text;

            nameLabel.color = nameHeld;
        }

        if (slotMarks == null)
            return;

        int index = slots != null ? slots.Index : -1;
        int carried = slots != null ? slots.Count : 0;
        for (int i = 0; i < slotMarks.Length; i++)
        {
            if (slotMarks[i] == null)
                continue;

            // A mark for a slot this body has not got is hidden rather than
            // dimmed: dimmed says "empty slot", and the player has no such
            // slot to fill.
            slotMarks[i].gameObject.SetActive(i < carried);
            slotMarks[i].color = i == index ? markOn : markOff;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (TouchLive && slots != null)
            slots.Swap();
    }
}
