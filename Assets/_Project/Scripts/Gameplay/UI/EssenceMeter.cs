using UnityEngine;
using UnityEngine.UI;

/*
 * The essence pool as a column of discrete pips, replacing the continuous bar
 * that was here first.
 *
 * Pips because both reference documents point the same way. The source HUD
 * shows the pool as a stack of circles (hud-reference.md, element 6), and the
 * buy menu shows every ability's cost in those same circles
 * (buy-menu-reference.md, Magic tab: "Each use" and "Essence Held" as pip
 * rows). That shared unit is the real argument: "this costs two of those" is
 * readable at a glance in a way that a number against a bar is not, and the
 * ability tiles draw their costs in the same pips.
 *
 * The objection to pips was that essence regenerates smoothly and pips
 * quantise it. Answered by filling the leading pip fractionally through its
 * alpha, so the pool still visibly creeps back between casts; only the whole
 * pips below it are hard-edged.
 *
 * Three states per pip, bottom to top, matching the pool's three bands:
 *
 *   full / part-full   available, and the top one of these is the one filling
 *   empty              spent, and coming back
 *   locked             reserved by what is assigned or running
 *
 * Locked is drawn at the *top* of the column, so reserving essence visibly
 * takes the top off the pool rather than eating into what you have. That is
 * the point of the ability model and the reason the meter exists at all.
 *
 * Presentation only. It reads Essence and never writes to it.
 */
public class EssenceMeter : MonoBehaviour
{
    [SerializeField, Required]
    private Essence essence;

    [Tooltip("Bottom to top. The builder fills this; each one is capacity / count essence.")]
    [SerializeField]
    private Image[] pips;

    [Header("Colours")]
    [Tooltip("A pip you can spend.")]
    [SerializeField]
    private Color available = new Color(1f, 0.72f, 0.26f, 0.95f);

    [Tooltip("Spent, and refilling.")]
    [SerializeField]
    private Color spent = new Color(1f, 0.72f, 0.26f, 0.13f);

    [Tooltip("Reserved by what is assigned or running. Deliberately a different hue, not just dimmer: it is not coming back while you carry what you carry.")]
    [SerializeField]
    private Color locked = new Color(0.55f, 0.62f, 0.72f, 0.5f);

    /// Point the meter at a different pool, for a scene where the body is
    /// spawned at runtime and no scene object can hold a reference to it.
    /// NetworkArena is that scene; TestArena wires this in the inspector and
    /// never calls it.
    public void Bind(Essence pool) => essence = pool;

    /// How much essence each pip is worth. Public because the ability tiles
    /// draw costs in the same unit, and the two must agree or the comparison
    /// the pips exist for is a lie.
    public float PerPip =>
        essence != null && pips != null && pips.Length > 0
            ? essence.Capacity / pips.Length
            : 0f;

    private void Update()
    {
        if (essence == null || pips == null)
            return;

        float unit = PerPip;
        if (unit <= 0f)
            return;

        float ceiling = essence.Ceiling;
        float have = essence.Available;

        for (int i = 0; i < pips.Length; i++)
        {
            Image pip = pips[i];
            if (pip == null)
                continue;

            float low = i * unit;

            // How much of this pip sits above the ceiling, and so is reserved.
            float reserved = Mathf.Clamp01((low + unit - ceiling) / unit);
            if (reserved > 0.5f)
            {
                pip.color = locked;
                continue;
            }

            // Otherwise it is somewhere between spent and available, and the
            // one pip straddling the line is drawn part-lit.
            pip.color = Color.Lerp(spent, available, Mathf.Clamp01((have - low) / unit));
        }
    }
}
