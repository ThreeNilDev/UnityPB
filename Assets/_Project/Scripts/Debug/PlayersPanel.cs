using UnityEngine;
using System.Collections.Generic;

/*
 * Who is on the field, and who is only watching. Spectators stay out of
 * the round count and are ignored by bot vision.
 */
public class PlayersPanel : DebugPanel
{
    private int builtCount = -1;

    public override string Title => "Players";

    public override bool NeedsRebuild => Combatant.All.Count != builtCount;

    public override void Build(DebugMenu menu, DebugWidgets ui)
    {
        IReadOnlyList<Combatant> all = Combatant.All;
        builtCount = all.Count;

        ui.Header($"Combatants ({all.Count})");

        for (int i = 0; i < all.Count; i++)
        {
            Combatant c = all[i];

            ui.Line(() => c == null ? "(gone)" : $"{c.name}  ·  {c.TeamId}  ·  {(c.IsEliminated ? "out" : "in play")}");
            ui.Toggle("Spectating", () => c != null && c.Spectating, v =>
            {
                if (c != null)
                    c.SetSpectating(v);
            });
        }
    }

    /// Out, or in play with what is left of 100. Health stopped being a hit
    /// counter, so "in play" alone now hides most of what is happening to a
    /// body: this is how you watch a bot wear down without shooting it all
    /// the way down.
    private static string Condition(Combatant c)
    {
        if (c.IsEliminated)
            return "out";

        Health health = c.Health;
        if (health == null)
            return "in play";

        return $"in play  ·  {Mathf.CeilToInt(health.Current)}/{Mathf.CeilToInt(health.Max)} hp";
    }
}
