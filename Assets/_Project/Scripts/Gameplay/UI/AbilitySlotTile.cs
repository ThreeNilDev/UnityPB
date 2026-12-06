using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/*
 * One ability slot on the HUD: what is in it, what it costs, whether you can
 * use it, and — on touch — the thing you tap to use it.
 *
 * It is one object rather than a readout plus a separate button because that
 * is what Chris asked for: on a phone the HUD tile *is* the control. A
 * separate row of buttons would duplicate on screen what the slot tiles
 * already say, on the display with least room to say anything twice.
 *
 * It is therefore **not** in TouchControls' list, unlike the stick, fire,
 * crouch and jump, and that is the one place this departs from the rule that
 * every on-screen control lives in that list. Those are controls and nothing
 * else, so on desktop they are deactivated outright. A slot tile is a HUD
 * element on every device: on desktop you still need to see what is in slot 2
 * and whether you can afford it, you just press 2 instead of touching it. So
 * it stays visible always and only its *raycasting* follows the device, which
 * it does itself, below.
 *
 * Two pip rows, which is the useful thing the buy-menu screenshots gave us.
 * The source shows every magic with "Each use" in gold pips and "Essence
 * Held" in white, and every tech with its "Essence loss" — two different
 * prices that a single number cannot express. The same split exists here:
 *
 *   cost pips      spent on every use, and back in a moment
 *   reserve pips   held and not coming back: what the ability locks while
 *                  assigned, plus what it invests while it is running
 *
 * So a tile with no gold pips and two pale ones is free to use and costs you
 * a fifth of your pool just to carry. That reads at a glance, and it is the
 * whole trade the ability design rests on.
 *
 * Both rows are drawn in the same pip unit as EssenceMeter, taken from the
 * meter itself so the two cannot drift apart.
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

    [Tooltip("Optional. The bracket either side, tinted with the tile so the whole thing reads as one state.")]
    [SerializeField]
    private Image frame;

    [Tooltip("Shown only while a sustained ability in this slot is running.")]
    [SerializeField]
    private Image runningMark;

    [Tooltip("Spent on each use. Drawn in the same unit as the essence meter.")]
    [SerializeField]
    private Image[] costPips;

    [Tooltip("Held while assigned, plus held while running. The price you cannot wait out.")]
    [SerializeField]
    private Image[] reservePips;

    [Tooltip("Where the pip unit comes from, so tile and meter cannot disagree.")]
    [SerializeField]
    private EssenceMeter meter;

    [Tooltip("Optional. Decides whether this tile takes taps; without one it never does.")]
    [SerializeField]
    private TouchControls touchControls;

    [Header("States")]
    [SerializeField]
    private Color empty = new Color(1f, 1f, 1f, 0.06f);

    [SerializeField]
    private Color ready = new Color(1f, 0.72f, 0.26f, 0.5f);

    [SerializeField]
    private Color tooExpensive = new Color(0.6f, 0.62f, 0.66f, 0.16f);

    [SerializeField]
    private Color running = new Color(1f, 0.85f, 0.5f, 0.85f);

    [Header("Pips")]
    [SerializeField]
    private Color costPip = new Color(1f, 0.72f, 0.26f, 0.95f);

    [SerializeField]
    private Color reservePip = new Color(0.78f, 0.84f, 0.92f, 0.8f);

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

        Color state = Colour(ability, active);
        tile.color = state;
        if (frame != null)
            frame.color = state;

        // An empty slot is not a button on any device.
        tile.raycastTarget = TouchLive && ability != null;

        if (runningMark != null)
            runningMark.enabled = active;

        float unit = meter != null ? meter.PerPip : 0f;

        // Reserved counts the investment only while it is actually running,
        // so the tile shows what is being held right now rather than what
        // would be held if you pressed it.
        float reserved = ability != null
            ? ability.EssenceLocked + (active ? ability.EssenceInvested : 0f)
            : 0f;

        Fill(costPips, ability != null ? ability.EssenceCost : 0f, unit, costPip);
        Fill(reservePips, reserved, unit, reservePip);
    }

    /// Lights one pip per unit of `amount`, rounded up so a cost smaller than
    /// a whole pip still shows as one: "it costs something" matters more at
    /// this size than exactly how much.
    private static void Fill(Image[] row, float amount, float unit, Color colour)
    {
        if (row == null)
            return;

        int lit = unit > 0f ? Mathf.CeilToInt(amount / unit - 0.001f) : 0;

        for (int i = 0; i < row.Length; i++)
        {
            if (row[i] == null)
                continue;

            row[i].enabled = i < lit;
            row[i].color = colour;
        }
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
