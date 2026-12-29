using UnityEngine;

/*
 * Settings you flick on to look at something, and off again.
 *
 * One static holder rather than a component, because the things it governs
 * are spread across bodies that do not exist when the option is set: a
 * networked body is spawned by Fusion at runtime and cannot hold a reference
 * to a scene object, and the body you want to look at is usually somebody
 * else's. A menu writes here and whoever cares listens.
 *
 * Persisted in PlayerPrefs, so it survives a scene change and a restart.
 * That is the point: the hit zones are checked across two machines, and
 * having to set it again on every launch of a phone build is how a debug aid
 * stops being used.
 *
 * Nothing here may affect the simulation. These are view options: two
 * machines with different settings must still agree about the game, which is
 * why the hit *zones* can be drawn or not while the hitboxes themselves are
 * untouched either way.
 */
public static class DebugOptions
{
    private const string HitZonesKey = "UnityPB.ShowHitZones";

    /// Raised when any option here changes, so a view already on screen
    /// updates without being asked. An event rather than polling because
    /// every body in the scene would otherwise be checking a static bool
    /// every frame for something that changes once an hour.
    public static event System.Action Changed;

    private static bool loaded;
    private static bool showHitZones;

    /// Draw the coloured hit zones over every body.
    ///
    /// **Off by default**, which is a change from how this started. The zones
    /// were on in NetworkArena because that scene existed to prove shooting
    /// worked and nothing else was in it. Now the bodies are humanoids, and
    /// an opaque stack of red, gold and blue capsules standing where the
    /// other player should be is not a debug aid -- it is the game looking
    /// broken. See the hit-zone note in CLAUDE.md.
    public static bool ShowHitZones
    {
        get
        {
            if (!loaded)
            {
                // Read lazily rather than in a static constructor: PlayerPrefs
                // is a Unity API and the first read of this may come from any
                // thread's first touch of the class.
                showHitZones = PlayerPrefs.GetInt(HitZonesKey, 0) != 0;
                loaded = true;
            }

            return showHitZones;
        }

        set
        {
            if (loaded && showHitZones == value)
                return;

            showHitZones = value;
            loaded = true;
            PlayerPrefs.SetInt(HitZonesKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    public static void ToggleHitZones() => ShowHitZones = !ShowHitZones;
}
