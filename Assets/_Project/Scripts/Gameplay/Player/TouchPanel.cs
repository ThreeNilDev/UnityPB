using UnityEngine;

/*
 * Shows and hides the on-screen touch controls while the game is running.
 *
 * A tab rather than an Inspector field because the moment you want this is
 * mid-session, on a phone or in the Simulator, with no Inspector to hand: the
 * sticks cover a third of the screen and sometimes you need to see what is
 * under them. The debug menu is uGUI and takes touch, so this is reachable
 * there.
 */
public class TouchPanel : DebugPanel
{
    private TouchControls touch;

    public override string Title => "Touch";

    public override void Build(DebugMenu menu, DebugWidgets ui)
    {
        if (touch == null)
            touch = Object.FindAnyObjectByType<TouchControls>();

        ui.Header("On-screen controls");

        if (touch == null)
        {
            ui.Line("No TouchControls in the scene. Rebuild the test arena.");
            return;
        }

        ui.Toggle("Show touch controls", () => touch.Shown, v => touch.SetShown(v));
        ui.Line("The stick, look area, and the fire, crouch and jump buttons. Hidden ones are "
                + "switched off, not just invisible, so they cannot be read either.");

        ui.Header("Input model");

        ui.Line(() => touch.IsTouchDevice
            ? "Touch: tap a cover marker to run to it."
            : "Keyboard and pad: hold Q and aim to pick cover, click or release to go.");
        ui.Line("Decided once at startup and not changed by the toggle above. "
                + "Set Mode on the TouchControls component to override it.");
    }
}
