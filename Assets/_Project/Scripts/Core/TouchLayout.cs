using UnityEngine;

/*
 * Where the on-screen controls go, and how big they are.
 *
 * One copy, because there are two of them. TestArenaBuilder lays out the
 * single-player HUD and NetTouchHud builds the networked one, and until now
 * both carried their own copy of every number -- so "make the fire button
 * bigger" meant editing two files and hoping, and the two screens were free
 * to drift apart without anything saying so.
 *
 * Measured against the canvases' 1920 x 1080 reference, so these are not
 * pixels on any real device: both HUDs scale with the screen. A height of 220
 * is a fifth of the screen's height whatever the phone is.
 *
 * The right-hand column is a stack and the order matters, bottom upward:
 * fire, jump, then the four ability tiles. Each entry's offset is its bottom
 * edge from the bottom of the screen, so changing a size means checking the
 * one above it still clears -- the comments carry the arithmetic.
 *
 * This is also the file a layout *editor* would write to, if the parked idea
 * of letting players arrange their own controls ever happens. Nothing here
 * assumes these are constants beyond the fact that nothing changes them yet.
 */
public static class TouchLayout
{
    // ---------------------------------------------------------- right hand

    /// Fire. The big one, and deliberately bigger than everything else:
    /// Chris, after playing on a phone, "a bit awkward to hit". It is the
    /// control you reach for without looking, in the middle of being shot at,
    /// so it gets the corner and the size. 150 before.
    ///
    /// Bottom edge 32, top edge 252.
    public static readonly Vector2 FireSize = new Vector2(220f, 220f);
    public static readonly Vector2 FireOffset = new Vector2(-32f, 32f);

    /// Jump, stacked above fire rather than mirrored opposite crouch: both
    /// are used mid-gunfight, so both belong under the right thumb.
    ///
    /// Bottom edge 272, which clears fire's top at 252. Top edge 402.
    public static readonly Vector2 JumpSize = new Vector2(130f, 130f);
    public static readonly Vector2 JumpOffset = new Vector2(-58f, 272f);

    /// The four ability tiles, above jump. First tile's bottom edge is 430,
    /// clearing jump's top at 402; each is 84 tall on a 96 pitch, so the
    /// fourth tops out at 802 of 1080.
    public static readonly Vector2 AbilityTileSize = new Vector2(84f, 84f);
    public const float AbilityTileX = -72f;
    public const float AbilityTileFirstY = 430f;
    public const float AbilityTilePitch = 96f;

    public static Vector2 AbilityTileOffset(int index) =>
        new Vector2(AbilityTileX, AbilityTileFirstY + index * AbilityTilePitch);

    // ----------------------------------------------------------- left hand

    /// Crouch, anchored to the left edge at mid height rather than in the
    /// bottom corner: the move stick plants itself wherever the thumb lands
    /// anywhere in the left half, so a button in the thumb's resting zone
    /// would keep stealing stick presses.
    public static readonly Vector2 CrouchSize = new Vector2(120f, 120f);
    public static readonly Vector2 CrouchOffset = new Vector2(40f, 0f);

    /// The move stick's handle. The stick itself is the whole left half of
    /// the screen and has no rect of its own worth naming.
    public static readonly Vector2 StickHandleSize = new Vector2(80f, 80f);

    // -------------------------------------------------------------- shared

    /// The tint every touch control is drawn with when untouched.
    /// TouchHoldButton brightens it on press.
    public static readonly Color Idle = new Color(1f, 1f, 1f, 0.3f);
}
