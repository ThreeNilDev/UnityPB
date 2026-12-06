using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/*
 * One ability slot on the HUD: what is in it, whether you can use it, and —
 * on touch — the thing you tap to use it.
 *
 * It is one object rather than a readout plus a separate button because that
 * is what Chris asked for: on a phone the HUD tile *is* the control. A
 * separate row of buttons would duplicate on screen what the slot tiles
 * already say, on the display where there is least room to say anything
 * twice.
 *
 * It is therefore **not** in TouchControls' list, unlike the stick, fire,
 * crouch and jump, and that is the one place this departs from the rule that
 * every on-screen control lives in that list. Those are controls and nothing
 * else, so on desktop they are deactivated outright. A slot tile is a HUD
 * element on every device: on desktop you still need to see what is in slot 2
 * and whether you can afford it, you just press 2 instead of touching it. So
 * it stays visible always and only its *raycasting* follows the device, which
 * it does itself, below. Hiding the touch controls from the debug menu stops
 * it taking taps for the same reason fire stops firing, without blanking the
 * readout.
 *
 * State is colour, not text. Nothing else on this HUD draws text and the
 * project has no font set up; names and numbers are on the debug HUD, which
 * is where they belong until there is real art.
 *
 * Layout from Assets/hud-reference.md, element 3 — but moved. The source put
 * the slots top-left and top-right; these sit in a column up the right edge
 * above the jump button, because on touch a tile you tap has to be under the
 * thumb that is already there, and because the reference's own reading of the
 * layout is that the right side is "what you can do right now".
 */
public class AbilitySlotTile : MonoBehaviour, IPointerDownHandler
{
    [SerializeField, Required]
    private AbilityLoadout loadout;

    [Tooltip("Which slot this tile shows. Matches the ability key of the same number.")]
    [SerializeField]
    private int slotIndex;

    [SerializeField, Required]
    private Image tile;

    [Tooltip("Shown only while a sustained ability in this slot is running.")]
    [SerializeField]
    private Image runningMark;

    [Tooltip("Optional. Decides whether this tile takes taps; without one it never does.")]
    [SerializeField]
    private TouchControls touchControls;

    [Header("States")]
    [SerializeField]
    private Color empty = new Color(1f, 1f, 1f, 0.08f);

    [SerializeField]
    private Color ready = new Color(0.45f, 0.85f, 1f, 0.55f);

    [SerializeField]
    private Color tooExpensive = new Color(1f, 1f, 1f, 0.15f);

    [SerializeField]
    private Color running = new Color(0.55f, 1f, 0.7f, 0.75f);

    /// Mirrors PlayerInputReader.TouchLive: the input model decides whether
    /// this is a control at all, and the debug menu's visibility toggle
    /// decides whether it is live right now. A tile nobody can see must not
    /// still be casting.
    private bool TouchLive =>
        touchControls != null && touchControls.IsTouchDevice && touchControls.Shown;

    private void Update()
    {
        if (loadout == null || tile == null)
            return;

        AbilityData ability = loadout.Slot(slotIndex);
        bool active = loadout.IsActive(slotIndex);

        tile.color = Colour(ability, active);

        // An empty slot is not a button on any device.
        tile.raycastTarget = TouchLive && ability != null;

        if (runningMark != null)
            runningMark.enabled = active;
    }

    private Color Colour(AbilityData ability, bool active)
    {
        if (ability == null)
            return empty;

        if (active)
            return running;

        Essence pool = loadout.Essence;
        bool affordable = pool == null
            || pool.CanAfford(ability.EssenceCost + ability.EssenceInvested);

        return affordable ? ready : tooExpensive;
    }

    /// Down rather than up, to match every other touch control here: the
    /// press edge is what the loadout latches, and waiting for the release
    /// would make abilities feel slower than the fire button.
    public void OnPointerDown(PointerEventData eventData)
    {
        if (!TouchLive || loadout == null)
            return;

        loadout.RequestActivate(slotIndex);
    }
}
