using UnityEngine;
using UnityEngine.UI;

/// Draws a GlyphShape as a few rectangles.
///
/// Works on a pool of bars handed in by the caller rather than creating
/// anything: it is called every time the selected row changes, and a screen
/// that allocates on every click is a screen that stutters on a phone. Bars
/// past the end of a shape are switched off rather than destroyed.
///
/// The coordinate space is a box about 44 units across with its origin at the
/// centre, so every number below reads as "this far from the middle".
public static class GlyphDrawer
{
    /// The most rectangles any one shape below uses. The caller builds this
    /// many bars once.
    public const int MaxBars = 5;

    public static void Draw(RectTransform[] bars, Image[] images, GlyphShape shape, Color colour)
    {
        if (bars == null || images == null)
            return;

        int used = 0;

        switch (shape)
        {
            // ---- magic ----

            // An up arrow: teleport goes where you are already going, and
            // upward is the half of it people do not expect.
            case GlyphShape.Arrow:
                Bar(bars, ref used, 0f, -3f, 5f, 26f, 0f);
                Bar(bars, ref used, -6f, 9f, 5f, 15f, 45f);
                Bar(bars, ref used, 6f, 9f, 5f, 15f, -45f);
                break;

            case GlyphShape.Cross:
                Bar(bars, ref used, 0f, 0f, 7f, 26f, 0f);
                Bar(bars, ref used, 0f, 0f, 26f, 7f, 0f);
                break;

            case GlyphShape.Tree:
                Bar(bars, ref used, 0f, -13f, 5f, 14f, 0f);
                Bar(bars, ref used, 0f, -2f, 22f, 5f, 0f);
                Bar(bars, ref used, 0f, 5f, 16f, 5f, 0f);
                Bar(bars, ref used, 0f, 12f, 10f, 5f, 0f);
                break;

            // Three spikes out of the ground, leaning apart.
            case GlyphShape.Spikes:
                Bar(bars, ref used, -9f, -2f, 5f, 20f, 18f);
                Bar(bars, ref used, 0f, 0f, 5f, 24f, 0f);
                Bar(bars, ref used, 9f, -2f, 5f, 20f, -18f);
                break;

            case GlyphShape.Figure:
                Bar(bars, ref used, 0f, 12f, 9f, 9f, 0f);
                Bar(bars, ref used, 0f, -2f, 11f, 16f, 0f);
                Bar(bars, ref used, 0f, -14f, 15f, 4f, 0f);
                break;

            case GlyphShape.Cloud:
                Bar(bars, ref used, -8f, -2f, 16f, 11f, 0f);
                Bar(bars, ref used, 1f, 4f, 14f, 12f, 0f);
                Bar(bars, ref used, 9f, -2f, 14f, 10f, 0f);
                break;

            // Three lines of moving air, longest at the top.
            case GlyphShape.Wind:
                Bar(bars, ref used, -2f, 8f, 26f, 4f, 0f);
                Bar(bars, ref used, 2f, 0f, 20f, 4f, 0f);
                Bar(bars, ref used, -4f, -8f, 14f, 4f, 0f);
                break;

            // ---- tech ----

            case GlyphShape.Bolt:
                Bar(bars, ref used, -4f, 8f, 6f, 17f, 22f);
                Bar(bars, ref used, 4f, -8f, 6f, 17f, 22f);
                break;

            // A gapped crosshair with a dot in it.
            case GlyphShape.Reticle:
                Bar(bars, ref used, 0f, 14f, 5f, 9f, 0f);
                Bar(bars, ref used, 0f, -14f, 5f, 9f, 0f);
                Bar(bars, ref used, -14f, 0f, 9f, 5f, 0f);
                Bar(bars, ref used, 14f, 0f, 9f, 5f, 0f);
                Bar(bars, ref used, 0f, 0f, 5f, 5f, 0f);
                break;

            // A pulse going out: widening bands above an emitter.
            case GlyphShape.Radar:
                Bar(bars, ref used, 0f, -16f, 5f, 5f, 0f);
                Bar(bars, ref used, 0f, -8f, 10f, 4f, 0f);
                Bar(bars, ref used, 0f, 0f, 18f, 4f, 0f);
                Bar(bars, ref used, 0f, 8f, 26f, 4f, 0f);
                break;

            // Swept lines: a shallow glide rather than a wing.
            case GlyphShape.Wing:
                Bar(bars, ref used, 0f, 7f, 28f, 4f, 10f);
                Bar(bars, ref used, -3f, -2f, 18f, 4f, 10f);
                Bar(bars, ref used, -6f, -11f, 10f, 4f, 10f);
                break;

            case GlyphShape.Cancel:
                Bar(bars, ref used, 0f, 0f, 28f, 6f, 45f);
                Bar(bars, ref used, 0f, 0f, 28f, 6f, -45f);
                break;

            // ---- weapons ----

            case GlyphShape.Pistol:
                Bar(bars, ref used, 2f, 3f, 18f, 6f, 0f);
                Bar(bars, ref used, -5f, -6f, 6f, 11f, 10f);
                break;

            case GlyphShape.Smg:
                Bar(bars, ref used, 3f, 4f, 22f, 6f, 0f);
                Bar(bars, ref used, -5f, -5f, 6f, 10f, 0f);
                Bar(bars, ref used, 3f, -6f, 5f, 11f, 0f);
                break;

            case GlyphShape.Rifle:
                Bar(bars, ref used, 2f, 3f, 30f, 5f, 0f);
                Bar(bars, ref used, -13f, 0f, 9f, 8f, 0f);
                Bar(bars, ref used, -2f, -5f, 5f, 9f, 0f);
                break;

            // Two barrels, which is the one thing a shotgun reads as.
            case GlyphShape.Shotgun:
                Bar(bars, ref used, 3f, 5f, 30f, 5f, 0f);
                Bar(bars, ref used, 3f, 0f, 30f, 4f, 0f);
                Bar(bars, ref used, -13f, 1f, 9f, 8f, 0f);
                break;

            case GlyphShape.Scoped:
                Bar(bars, ref used, 2f, 1f, 32f, 4f, 0f);
                Bar(bars, ref used, 3f, 8f, 12f, 5f, 0f);
                Bar(bars, ref used, -14f, -2f, 9f, 7f, 0f);
                Bar(bars, ref used, -2f, -6f, 5f, 8f, 0f);
                break;

            case GlyphShape.Triple:
                Bar(bars, ref used, 6f, 6f, 22f, 3f, 0f);
                Bar(bars, ref used, 6f, 1f, 22f, 3f, 0f);
                Bar(bars, ref used, 6f, -4f, 22f, 3f, 0f);
                Bar(bars, ref used, -11f, 1f, 10f, 16f, 0f);
                break;

            case GlyphShape.Tube:
                Bar(bars, ref used, 2f, 4f, 30f, 9f, 0f);
                Bar(bars, ref used, -4f, -6f, 5f, 9f, 0f);
                break;

            case GlyphShape.Blade:
                Bar(bars, ref used, 3f, 3f, 5f, 32f, 35f);
                Bar(bars, ref used, -7f, -10f, 14f, 4f, 35f);
                break;

            case GlyphShape.Grenade:
                Bar(bars, ref used, 0f, -3f, 13f, 15f, 0f);
                Bar(bars, ref used, 0f, 8f, 7f, 5f, 0f);
                Bar(bars, ref used, 6f, 11f, 8f, 3f, 0f);
                break;

            // ---- types ----
            //
            // Head and torso only, and the proportions carry the information:
            // the Dwarf is short and broad, the Elf is tall and narrow, the
            // Troll is simply more to hit. That is the difference the types
            // are built around, so the glyph may as well be the point.

            case GlyphShape.BodySmall:
                Bar(bars, ref used, 0f, 9f, 10f, 10f, 0f);
                Bar(bars, ref used, 0f, -5f, 14f, 14f, 0f);
                break;

            case GlyphShape.BodyMedium:
                Bar(bars, ref used, 0f, 12f, 9f, 9f, 0f);
                Bar(bars, ref used, 0f, -3f, 12f, 18f, 0f);
                break;

            case GlyphShape.BodySlim:
                Bar(bars, ref used, 0f, 15f, 8f, 8f, 0f);
                Bar(bars, ref used, 0f, -1f, 9f, 22f, 0f);
                break;

            case GlyphShape.BodyLarge:
                Bar(bars, ref used, 0f, 13f, 12f, 11f, 0f);
                Bar(bars, ref used, 0f, -4f, 20f, 20f, 0f);
                break;
        }

        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] == null)
                continue;

            images[i].enabled = i < used;
            images[i].color = colour;
        }
    }

    /// One rectangle, centred on (x, y) in the glyph's own space.
    private static void Bar(
        RectTransform[] bars, ref int used, float x, float y, float width, float height, float rotation)
    {
        if (used >= bars.Length)
        {
            // Would mean a shape above outgrew MaxBars. Silent truncation here
            // would just lose part of a picture with nothing to say why.
            Debug.LogWarning($"GlyphDrawer: a shape needs more than {bars.Length} bars, so part of it is missing.");
            return;
        }

        RectTransform bar = bars[used++];
        bar.anchoredPosition = new Vector2(x, y);
        bar.sizeDelta = new Vector2(width, height);
        bar.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }
}
