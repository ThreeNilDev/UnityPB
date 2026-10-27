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
}
