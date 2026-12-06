/// The little drawing on a catalogue card.
///
/// Named by what each one *looks like* rather than by which entry uses it, so
/// a shape can serve more than one row and renaming an entry never orphans
/// its picture. `GlyphDrawer` turns these into a handful of rectangles.
///
/// Crude on purpose. Nothing in this project has imported art, every image on
/// the HUD is a sprite-less box, and a glyph made of four boxes is readable at
/// a glance while costing nothing and needing nobody. When real icons exist
/// these are deleted, and the only thing lost is one enum.
public enum GlyphShape
{
    None,

    // Magic.
    Arrow,
    Cross,
    Tree,
    Spikes,
    Figure,
    Cloud,
    Wind,

    // Tech.
    Bolt,
    Reticle,
    Radar,
    Wing,
    Cancel,

    // Weapons, all side-on with the barrel pointing right.
    Pistol,
    Smg,
    Rifle,
    Shotgun,
    Scoped,
    Triple,
    Tube,
    Blade,
    Grenade,

    // Types. Four silhouettes that differ in the way the types are meant to:
    // how big a target each one is.
    BodySmall,
    BodyMedium,
    BodySlim,
    BodyLarge,
}
