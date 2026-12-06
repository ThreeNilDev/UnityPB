using UnityEngine;
using UnityEngine.UI;

/*
 * The essence pool as one bar in three bands, bottom to top: what you can
 * spend, what you have spent and are getting back, and what is reserved and
 * is not coming back while you carry what you carry.
 *
 * Layout from Assets/hud-reference.md, element 6 — the source put this
 * bottom-left as a column of discrete pips. Two changes, both deliberate:
 *
 *   A bar rather than pips, because the reference's own test for choosing is
 *   whether the resource regenerates smoothly, and essence does: it refills
 *   continuously at regenPerSecond. Pips would quantise a number that is not
 *   quantised, and the costs (20, 25) do not divide a 100 pool into a sensible
 *   pip count anyway.
 *
 *   Top-left rather than bottom-left, because on touch the bottom-left corner
 *   is the move stick and the crouch button. The reference's "Mobile clash"
 *   note names the top-left as the alternative.
 *
 * The three bands always fill the bar exactly: available + depleted is the
 * ceiling, and ceiling + reserved is capacity. So the bar's total length is
 * the *capacity*, and watching the reserved band grow as you assign things is
 * the point — it shows capacity being taken away rather than a wait being
 * imposed, which is the whole trade the ability design rests on.
 *
 * Presentation only. It reads Essence and never writes to it.
 */
public class EssenceBar : MonoBehaviour
{
    [SerializeField, Required]
    private Essence essence;

    [Tooltip("Fills from the bottom. What can be spent right now.")]
    [SerializeField, Required]
    private Image available;

    [Tooltip("Sits above available. Spent, and refilling.")]
    [SerializeField, Required]
    private Image depleted;

    [Tooltip("Sits at the top. Held by what is assigned or running, and not coming back until it is dropped.")]
    [SerializeField, Required]
    private Image reserved;

    private void Update()
    {
        if (essence == null)
            return;

        float capacity = essence.Capacity;
        if (capacity <= 0f)
            return;

        float availableTop = essence.Available / capacity;
        float depletedTop = availableTop + essence.Depleted / capacity;

        Span(available, 0f, availableTop);
        Span(depleted, availableTop, depletedTop);
        Span(reserved, depletedTop, 1f);
    }

    /// Bands are anchored rather than scaled, so they stay correct whatever
    /// the bar is resized to on a different aspect ratio.
    private static void Span(Image image, float from, float to)
    {
        if (image == null)
            return;

        from = Mathf.Clamp01(from);
        to = Mathf.Clamp01(to);

        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, from);
        rect.anchorMax = new Vector2(1f, to);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // A zero-height band would still draw its one-pixel edge.
        image.enabled = to - from > 0.001f;
    }
}
