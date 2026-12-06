using UnityEngine;

/// Which page of the menu an entry belongs on. The source split its buy menu
/// into Weapons, Magic, Tech and Team; the first three are content and are
/// kept, and Team is replaced by Types, because a roster of other players is
/// not a thing this game has yet and the four types are.
public enum CatalogueTab
{
    Weapons,
    Magic,
    Tech,
    Types,
}

/// How much of an entry actually exists in the project.
///
/// This is the point of the catalogue. Chris asked for the menu as "a good
/// visual representation of what's left to be built", so an entry that is
/// only planned is still listed, still readable, and says plainly that it is
/// not there — rather than being left out and leaving the menu looking
/// finished when the game is not.
///
/// It mirrors how the source greyed out what you could not afford but still
/// let you read it. Same idea, different reason: there, you could not pay for
/// it; here, nobody has written it.
public enum BuildStatus
{
    /// In the project and working.
    Built,

    /// Partly in the project, with a named gap. Wired Reflexes is the example:
    /// its speed and jump work, its self-injury does not.
    Partial,

    /// Designed only. Everything about it here comes from the docs.
    Planned,
}

/// One row of the catalogue.
///
/// A plain serialisable class rather than an asset each, because 25 of these
/// are a list of facts, not 25 things that need their own GUIDs and their own
/// files. The ones that have become real point at the asset that made them
/// real, and take their numbers from it, so a price can never be stated twice
/// and drift.
[System.Serializable]
public class CatalogueEntry
{
    [Tooltip("As shown on the card. Currently the source's own name, as a development placeholder -- see CLAUDE.md.")]
    public string displayName;

    [Tooltip("The original name to replace displayName with. Kept here so choosing them again is not work that has to be redone.")]
    public string proposedName;

    public CatalogueTab tab;

    [Tooltip("The little drawing on the card. Named by shape, so renaming an entry never orphans its picture.")]
    public GlyphShape glyph;

    public BuildStatus status;

    [Tooltip("One line on what it does, as the source's detail card had.")]
    [TextArea(2, 4)]
    public string summary;

    [Tooltip("What is missing, for anything not finished. The useful half of this whole screen.")]
    [TextArea(2, 4)]
    public string gap;

    [Tooltip("The asset, once there is one. Its numbers win over the planned ones below, so a built entry cannot misquote its own price.")]
    public AbilityData ability;

    [Tooltip("Planned per-use essence, for entries with no asset yet. 0 means undecided.")]
    public float plannedCost;

    [Tooltip("Planned held essence, for entries with no asset yet. 0 means undecided.")]
    public float plannedReserve;

    /// Spent on each use. Read off the asset where one exists, so the menu
    /// and the HUD cannot disagree about what Teleport costs.
    public float Cost => ability != null ? ability.EssenceCost : plannedCost;

    /// Held rather than spent: locked while assigned plus invested while
    /// running, which is the one number a player feels as "this ability costs
    /// me capacity".
    public float Reserve => ability != null
        ? ability.EssenceLocked + ability.EssenceInvested
        : plannedReserve;

    /// Whether the numbers above mean anything yet. A planned entry with no
    /// figures should say "not costed" rather than draw an empty price, which
    /// would read as free.
    public bool Costed => ability != null || plannedCost > 0f || plannedReserve > 0f;
}
