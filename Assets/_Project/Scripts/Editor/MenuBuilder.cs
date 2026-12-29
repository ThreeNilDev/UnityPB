using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/*
 * Builds the front screen: Menu.unity, and the build order that makes it the
 * scene a build boots into.
 *
 * The scene itself is almost nothing -- a camera and one component -- because
 * MainMenu lays itself out, for the reason NetLobbyUI and BuyMenu give. What
 * is actually worth having a builder for is AddSceneToBuild below: three
 * builders now write to Build Settings and the order among them decides what
 * a build starts in, which is exactly the thing Chris asked to change.
 *
 * Runs by itself the first time the editor loads without the scene on disk,
 * and again from Tools > UnityPB > Rebuild Menu.
 */
[InitializeOnLoad]
public static class MenuBuilder
{
    private const string Root = "Assets/_Project";
    private const string ScenePath = Root + "/Scenes/Menu.unity";
    private const string AutoBuildKey = "UnityPB.MenuAutoBuildTried";

    private const string FontPath =
        "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    static MenuBuilder()
    {
        if (Application.isBatchMode || SessionState.GetBool(AutoBuildKey, false))
            return;
        SessionState.SetBool(AutoBuildKey, true);
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(ScenePath))
            {
                // The scene is there but the list may not lead with it: the
                // network arena used to force itself to the front and an old
                // project still has that order saved.
                AddSceneToBuild();
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Build();
        };
    }

    [MenuItem("Tools/UnityPB/Rebuild Menu")]
    private static void RebuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    private static void Build()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Solid colour rather than a skybox. The menu's own backdrop covers
        // the screen anyway, so a skybox would only be a few milliseconds of
        // nothing on a phone -- and the one frame before the UI is built
        // would flash whatever the skybox is instead of the menu's colour.
        var cameraObject = new GameObject("Menu Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.06f, 0.07f, 0.09f, 1f);

        // There is nothing in this scene to render, but a Camera with no
        // AudioListener in the scene logs a warning on every load, and the
        // next scene brings its own.
        cameraObject.AddComponent<AudioListener>();

        var menuObject = new GameObject("Main Menu");
        MainMenu menu = menuObject.AddComponent<MainMenu>();

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null)
            Set(menu, "font", font);
        else
            Debug.LogWarning(
                $"MenuBuilder: no TMP font at {FontPath}, so the menu falls back to the one in " +
                "TMP's own settings. Import TextMesh Pro's essentials if the text does not draw.");

        // No EventSystem object here: MainMenu calls UIInputBootstrap in
        // Awake, which makes one with the right input module. Building it in
        // the scene instead would need the same check anyway, because a
        // committed EventSystem can carry the old Input Manager module and
        // that throws outright with activeInputHandler: 1.

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuild();

        Debug.Log("MenuBuilder: built Menu.unity and put it first in Build Settings.");
    }

    /// Menu first, everything else behind it in the order it was already in.
    ///
    /// Public because the arena builders call it. NetworkArenaBuilder used to
    /// force *itself* to index 0 on every rebuild, with a comment saying the
    /// network arena is the one that should boot because testing two peers
    /// needs a build. That was right while a build could only do one thing.
    /// Now the menu is what a build should boot into, and it is the menu that
    /// chooses -- so both arenas ask for this instead of fighting over the
    /// front.
    ///
    /// Idempotent, and it never drops an entry it did not add: a scene
    /// somebody has put in the list by hand keeps its place in the tail.
    public static void AddSceneToBuild()
    {
        if (!File.Exists(ScenePath))
            return;

        EditorBuildSettingsScene[] others =
            EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToArray();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
            .Concat(others)
            .ToArray();
    }

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Debug.LogError($"MenuBuilder: {target.GetType().Name} has no serialized field '{field}'.");
            return;
        }

        property.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
