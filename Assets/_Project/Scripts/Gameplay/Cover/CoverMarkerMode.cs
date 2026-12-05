/*
 * How the player picks a cover marker.
 *
 * These are not two skins on one interaction, they are two different ones,
 * because the pointer means something different on each device. On a phone the
 * finger is the aim, so the marker is a button. On desktop the cursor is
 * locked away by mouse look, so there is no pointer to click with and the
 * crosshair has to do the aiming instead.
 */
public enum CoverMarkerMode
{
    /// Markers are buttons: touch one to run to it.
    Tap,

    /// Markers are a read-out. The one nearest the crosshair is highlighted
    /// and committed with a key; they do not take pointer input at all.
    Aim,
}
