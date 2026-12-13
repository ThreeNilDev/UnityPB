using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/*
 * The health bar: a horizontal track with a fill across it and the number
 * beside it.
 *
 * A bar rather than the pips the essence meter uses, and the difference is
 * not decoration. Essence is spent in whole named amounts — this costs two of
 * those — so a quantised readout is the useful one. Damage arrives in
 * arbitrary numbers: 20 from a torso hit, 40 from a head, 17 from the same
 * weapon at forty metres. Pips would round all of that into the same picture.
 * What you need from health is "how much of me is left" and "will the next
 * one kill me", and a continuous bar answers both.
 *
 * **Bottom-centre, and that is a departure.** The source puts health
 * bottom-right beside the weapon, and hud-reference.md element 9 says so.
 * Bottom-right on touch is fire and jump, which is the same clash that moved
 * essence to the top-left and the round clock to the top-centre. Bottom-centre
 * is genuinely empty on both devices — the stick is bottom-left, crouch is the
 * left edge, the ability tiles and jump are the right — so it needs no
 * per-device layout, which is worth more here than matching the reference.
 *
 * Horizontal for the same reason the clock is where it is: it is the shape
 * that fits the space that was free.
 *
 * Presentation only. It reads Health and never writes to it.
 */
public class HealthBar : MonoBehaviour
{
    [SerializeField, Required]
    private Health health;

    [Tooltip("The coloured part. Its width is driven by the fraction, by anchor rather than by size, so the bar keeps its proportions at any resolution.")]
    [SerializeField, Required]
    private RectTransform fill;

    [SerializeField, Required]
    private Image fillImage;

    [Tooltip("Optional. The number, beside the bar. Written only when it changes.")]
    [SerializeField]
    private TextMeshProUGUI label;

    [Header("Colours")]
    [Tooltip("Health you still have.")]
    [SerializeField]
    private Color healthy = new Color(0.45f, 0.85f, 0.5f, 0.9f);

    [Tooltip("Health you still have, when there is not much of it. A warning, like the round clock's last seconds.")]
    [SerializeField]
    private Color low = new Color(0.95f, 0.35f, 0.3f, 0.95f);

    [Tooltip("The number, matching the fill so the two read as one thing.")]
    [SerializeField]
    private Color labelColour = new Color(0.92f, 0.95f, 0.92f, 0.9f);

    [Header("Behaviour")]
    [Tooltip("Below this fraction the bar turns to the low colour.")]
    [SerializeField, Range(0f, 1f)]
    private float lowFraction = 0.3f;

    /// What the label was last written from, so the text is set only when the
    /// number on screen would actually differ. Setting text rebuilds the
    /// mesh, and Update runs every frame — the same rule the ability tiles
    /// and the round clock follow.
    private int shown = -1;

    private readonly StringBuilder text = new StringBuilder(4);

    /// Point the bar at a different body, for a scene where the body is
    /// spawned at runtime and no scene object can hold a reference to it.
    /// NetworkArena is that scene; TestArena wires this in the inspector and
    /// never calls it. The twin of EssenceMeter.Bind.
    public void Bind(Health body) => health = body;

    private void Update()
    {
        if (health == null || fill == null)
            return;

        float fraction = health.Fraction;

        // Width by anchor, not sizeDelta: the fill then tracks the track's
        // own width and nothing has to be told how wide the bar is.
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(fraction, 1f);

        if (fillImage != null)
            fillImage.color = fraction <= lowFraction ? low : healthy;

        if (label == null)
            return;

        // Rounded up, for the same reason the round clock rounds up counting
        // down: at 0.4 health left you are alive, and a bar reading 0 while
        // you are still standing is the usual way one of these lies.
        int points = Mathf.CeilToInt(health.Current);
        label.color = labelColour;

        if (points == shown)
            return;

        shown = points;
        text.Clear();
        text.Append(points);
        label.SetText(text);
    }
}
