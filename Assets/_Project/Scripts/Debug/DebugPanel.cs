/*
 * One tab in the developer menu. Same shape as BotAction: small, self
 * contained, added or removed by editing one array.
 *
 * A tab describes its controls once, in Build, as getters and setters. The
 * menu keeps them showing current values; the tab only rebuilds when what
 * it shows changes shape (a bot added or removed, a different bot picked).
 */
public abstract class DebugPanel
{
    public abstract string Title { get; }

    /// Creates this tab's controls. Called when the tab is shown and whenever it needs rebuilding.
    public abstract void Build(DebugMenu menu, DebugWidgets ui);

    /// Checked a few times a second while the tab is showing. True when the
    /// set of things to show has changed, so the controls are rebuilt.
    public virtual bool NeedsRebuild => false;

    /// Called once when the tab is selected, before it is built.
    public virtual void Open(DebugMenu menu) { }
}
