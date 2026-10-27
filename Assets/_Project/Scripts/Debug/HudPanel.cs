using System.Collections.Generic;

/*
 * The overlay itself and the menu's own look. Each bot's block on the HUD
 * can be collapsed from here; the HUD can't take taps of its own, being IMGUI.
 */
public class HudPanel : DebugPanel
{
    private readonly List<string> builtGroups = new List<string>();
    private readonly List<string> currentGroups = new List<string>();

    public override string Title => "HUD";

    /// Rebuild when a bot's block appears or disappears on the HUD.
    public override bool NeedsRebuild
    {
        get
        {
            DebugHud.GetGroupNames(currentGroups);
            if (currentGroups.Count != builtGroups.Count)
                return true;

            for (int i = 0; i < currentGroups.Count; i++)
                if (currentGroups[i] != builtGroups[i])
                    return true;

            return false;
        }
    }

    public override void Build(DebugMenu menu, DebugWidgets ui)
    {
        DebugHud.GetGroupNames(builtGroups);

        DebugHud hud = menu.Hud;
        if (hud == null)
        {
            ui.Line("No DebugHud assigned on the DebugMenu.");
            return;
        }

        ui.Header("Overlay");

        ui.Toggle("Show HUD", () => hud.Show, v => hud.Show = v);
        ui.IntSlider("Columns", 1, 4, () => hud.Columns, v => hud.Columns = v);
        ui.IntSlider("Font size", 10, 48, () => hud.FontSize, v => hud.FontSize = v);

        ui.Header("Show on HUD");

        for (int i = 0; i < builtGroups.Count; i++)
        {
            string group = builtGroups[i];
            ui.Toggle(group, () => !DebugHud.IsCollapsed(group), v => DebugHud.SetCollapsed(group, !v));
        }

        ui.BeginRow();
        ui.Button("Collapse all", () => DebugHud.SetAllCollapsed(true));
        ui.Button("Expand all", () => DebugHud.SetAllCollapsed(false));
        ui.EndRow();

        ui.Header("Menu");

        ui.IntSlider("Menu font", 10, 40, () => menu.FontSize, v => menu.FontSize = v);
        ui.Slider("Menu scale", 0.5f, 3f, () => menu.UiScale, v => menu.UiScale = v, 0.1f);
        ui.Line("Font changes the text only; scale changes the whole menu.");
    }
}
