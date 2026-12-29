using UnityEngine;
using UnityEngine.SceneManagement;

/*
 * Moving between the three scenes, and the only place that knows their names.
 *
 * Until now a build booted straight into whichever scene was index 0 and
 * stayed there: NetworkArena, with no way to reach TestArena, and TestArena
 * with no way out at all -- there was not even a quit in it. One build could
 * therefore be played offline *or* online, never both, which is what Chris
 * asked to fix.
 *
 * By name rather than by build index on purpose. An index is a position in a
 * list three different builders write to, so it moves when any of them runs;
 * a name does not. Fusion is the exception and has to stay one: NetLauncher
 * hands it SceneRef.FromIndex of the *active* scene, which is read at
 * runtime, so it keeps working whatever order the list ends up in.
 *
 * Every load is guarded. A scene that is not in Build Settings cannot be
 * loaded, and SceneManager's own failure for that is an exception mid-frame
 * with the old scene already half gone. Asking first turns it into one
 * readable line that names the scene and what to rebuild.
 */
public static class SceneFlow
{
    /// The names, which must match the file names the builders save.
    public const string Menu = "Menu";
    public const string Offline = "TestArena";
    public const string Online = "NetworkArena";

    /// Whether this scene is in Build Settings and so can be loaded at all.
    /// The menu asks before offering a button, so a missing scene is a
    /// greyed-out button with a reason rather than a crash on press.
    public static bool CanLoad(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);

    /// True if the load started. False, with one error line, if it could not.
    public static bool Load(string sceneName)
    {
        if (!CanLoad(sceneName))
        {
            Debug.LogError(
                $"SceneFlow: '{sceneName}' is not in Build Settings, so it cannot be loaded. " +
                "Rebuild it from Tools > UnityPB -- each builder adds its own scene to the list.");
            return false;
        }

        // Hand the cursor back before the scene changes. Nothing resets the
        // lock on a load, and TestArena captures it while you play, so a menu
        // arrived at from a running game would be a menu with no pointer --
        // the same trap NetLauncher's Escape handling exists to get out of.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene(sceneName);
        return true;
    }

    public static bool LoadMenu() => Load(Menu);

    public static bool LoadOffline() => Load(Offline);

    public static bool LoadOnline() => Load(Online);

    /// Out of the game entirely. Here rather than copied into each screen
    /// because the editor half of it is easy to forget, and a build that
    /// cannot be quit is how this started.
    public static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
