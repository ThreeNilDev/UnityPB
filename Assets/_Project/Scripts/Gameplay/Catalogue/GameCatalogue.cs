using UnityEngine;

/// Everything the game is meant to let you buy or be, built or not.
///
/// One asset, so the plan has a single home that is data rather than prose.
/// `docs/feature-gap.md` is still the argument — why each thing matters, what
/// it would cost to build, what order to do it in — and this is the list, in
/// the form the menu can draw.
///
/// Keeping it as an asset rather than a hard-coded array matters for one
/// reason: an entry stops being a plan by having its `ability` filled in, and
/// that is a drag-and-drop in the inspector rather than a code change. The
/// menu then shows it as built and quotes the asset's real numbers.
[CreateAssetMenu(menuName = "UnityPB/Game Catalogue", fileName = "GameCatalogue")]
public class GameCatalogue : ScriptableObject
{
    [SerializeField]
    private CatalogueEntry[] entries = new CatalogueEntry[0];

    public int Count => entries != null ? entries.Length : 0;

    public CatalogueEntry Get(int index) =>
        entries != null && index >= 0 && index < entries.Length ? entries[index] : null;

    /// How many entries are on one page, and how many of those exist. Counted
    /// rather than stored, so the progress line cannot be stale — it is right
    /// the moment an `ability` is assigned.
    public void Tally(CatalogueTab tab, out int built, out int total)
    {
        built = 0;
        total = 0;

        for (int i = 0; i < Count; i++)
        {
            CatalogueEntry entry = entries[i];
            if (entry == null || entry.tab != tab)
                continue;

            total++;
            if (entry.status == BuildStatus.Built)
                built++;
        }
    }

    /// The same count across every page, for the header.
    public void TallyAll(out int built, out int total)
    {
        built = 0;
        total = 0;

        for (int i = 0; i < Count; i++)
        {
            CatalogueEntry entry = entries[i];
            if (entry == null)
                continue;

            total++;
            if (entry.status == BuildStatus.Built)
                built++;
        }
    }
}
