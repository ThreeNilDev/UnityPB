#if UNITYPB_FUSION
using System.IO;
using System.Linq;
using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/*
 * Builds the networked test scene: a small walled field with some boxes to
 * move around, four spawn points, the launcher, and the NetPlayer prefab.
 *
 * Kept apart from the single-player TestArena on purpose: the bots, cover and
 * rounds there aren't networked yet, and come across one system at a time.
 *
 * Runs by itself the first time the networking code switches on, and again
 * from Tools > UnityPB > Rebuild Network Arena.
 */
[InitializeOnLoad]
public static class NetworkArenaBuilder
{
    private const string Root = "Assets/_Project";
    private const string ScenePath = Root + "/Scenes/NetworkArena.unity";
    private const string PrefabPath = Root + "/Prefabs/Network/NetPlayer.prefab";
    private const string InputPath = Root + "/Input/PlayerControls.inputactions";
    private const string AutoBuildKey = "UnityPB.NetworkArenaAutoBuildTried";

    static NetworkArenaBuilder()
    {
        if (Application.isBatchMode || SessionState.GetBool(AutoBuildKey, false))
            return;
        SessionState.SetBool(AutoBuildKey, true);
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(ScenePath))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Build();
        };
    }

    [MenuItem("Tools/UnityPB/Rebuild Network Arena")]
    private static void RebuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    public static void Build()
    {
        foreach (string folder in new[] { "Scenes", "Prefabs", "Materials" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{folder}"))
                AssetDatabase.CreateFolder(Root, folder);
        if (!AssetDatabase.IsValidFolder($"{Root}/Prefabs/Network"))
            AssetDatabase.CreateFolder($"{Root}/Prefabs", "Network");

        Material ground = MakeMaterial("Ground", new Color(0.35f, 0.5f, 0.3f));
        Material block = MakeMaterial("Bunker", new Color(0.75f, 0.7f, 0.55f));
        Material playerMat = MakeMaterial("NetPlayer", new Color(0.9f, 0.55f, 0.15f));

        MakePlayerPrefab(playerMat);

        // Re-resolve the prefab from disk before wiring it into the scene.
        // Two hazards here, both found the hard way in TestArenaBuilder and
        // listed as known risk 3:
        //
        //  - the reference SaveAsPrefabAsset returns goes stale once the
        //    prefab is imported, and a stale one serialises as null;
        //  - a *component* reference taken straight from LoadAssetAtPath<T>
        //    serialises as {fileID: 0} even when the component is there,
        //    while the main GameObject asset resolves correctly.
        //
        // So Refresh first, so the new prefab is registered, then load the
        // GameObject and take the NetworkObject off that. playerPrefab is a
        // NetworkObject field, which is exactly the component case.
        //
        // Worth the care: a null playerPrefab means Spawn is never called, so
        // nobody appears and it reads as a networking failure rather than as
        // a missing reference.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameObject playerGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        NetworkObject player = playerGo == null ? null : playerGo.GetComponent<NetworkObject>();
        if (player == null)
            Debug.LogError($"NetworkArenaBuilder: could not reload {PrefabPath}; the launcher will have no player prefab.");
        BuildScene(player, ground, block);

        // Then fix the reference up, because it does not survive the build.
        // See RepairPlayerPrefab: this is the step that actually works.
        RepairPlayerPrefab();
        AddSceneToBuild();

        AssetDatabase.SaveAssets();

        Debug.Log(
            $"NetworkArenaBuilder: built {ScenePath}, and put it first in Build Settings so a " +
            "build starts here rather than in TestArena.\n" +
            "One player: press Play, then Quick Play.\n" +
            "Two players: File > Build And Run, Quick Play in the build, then Play in the editor " +
            "and Quick Play with the same session name. Whoever goes first hosts.\n" +
            "Tick Development Build if you want the debug HUD in the build: it is compiled out of " +
            "a release build by design.");
    }

    // ---------------------------------------------------------------- prefab

    private static void MakePlayerPrefab(Material mat)
    {
        var root = new GameObject("NetPlayer");
        NetworkObject networkObject = root.AddComponent<NetworkObject>();

        Rigidbody body = root.GetComponent<Rigidbody>();
        if (body == null)
            body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;

        root.AddComponent<SimpleKCC>();
        NetPlayer netPlayer = root.AddComponent<NetPlayer>();

        // The KCC's origin is at the feet.
        GameObject visual = new GameObject("Body");
        visual.transform.SetParent(root.transform, false);
        Primitive(PrimitiveType.Capsule, "Capsule", visual.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), mat);
        Primitive(PrimitiveType.Cube, "Visor", visual.transform, new Vector3(0f, 1.55f, 0.3f), new Vector3(0.45f, 0.15f, 0.15f), null);

        Transform pivot = new GameObject("Camera Pivot").transform;
        pivot.SetParent(root.transform, false);
        pivot.localPosition = new Vector3(0f, 1.6f, 0f);

        var camObject = new GameObject("View Camera");
        camObject.transform.SetParent(pivot, false);
        Camera cam = camObject.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 75f;
        cam.enabled = false;
        AudioListener listener = camObject.AddComponent<AudioListener>();
        listener.enabled = false;

        Set(netPlayer, "cameraPivot", pivot);
        Set(netPlayer, "viewCamera", cam);
        Set(netPlayer, "body", visual);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        // Nothing is returned: Build re-resolves it from disk, because the
        // reference this would hand back serialises as null once the prefab
        // is imported. See the comment in Build.
    }

    // ---------------------------------------------------------------- scene

    private static void BuildScene(NetworkObject playerPrefab, Material groundMat, Material blockMat)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sun = new GameObject("Directional Light");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 30 x 50 m, like the single-player field.
        Transform field = new GameObject("Field").transform;
        Primitive(PrimitiveType.Plane, "Ground", field, Vector3.zero, new Vector3(3f, 1f, 5f), groundMat, keepCollider: true);
        Primitive(PrimitiveType.Cube, "Wall", field, new Vector3(-15.5f, 1.5f, 0f), new Vector3(1f, 3f, 50f), blockMat, true);
        Primitive(PrimitiveType.Cube, "Wall", field, new Vector3(15.5f, 1.5f, 0f), new Vector3(1f, 3f, 50f), blockMat, true);
        Primitive(PrimitiveType.Cube, "Wall", field, new Vector3(0f, 1.5f, -25.5f), new Vector3(32f, 3f, 1f), blockMat, true);
        Primitive(PrimitiveType.Cube, "Wall", field, new Vector3(0f, 1.5f, 25.5f), new Vector3(32f, 3f, 1f), blockMat, true);

        // Something to hide behind and something to jump on.
        float[] rows = { -12f, -5f, 5f, 12f };
        float[] columns = { -8f, 0f, 8f };
        foreach (float z in rows)
            foreach (float x in columns)
                Primitive(PrimitiveType.Cube, "Block", field, new Vector3(x, 0.6f, z), new Vector3(3f, 1.2f, 0.8f), blockMat, true);
        Primitive(PrimitiveType.Cube, "Step", field, new Vector3(-10f, 0.25f, 0f), new Vector3(2f, 0.5f, 2f), blockMat, true);
        Primitive(PrimitiveType.Cube, "Platform", field, new Vector3(-10f, 0.75f, 2.5f), new Vector3(2f, 1.5f, 3f), blockMat, true);

        Transform spawns = new GameObject("Spawn Points").transform;
        Transform[] points =
        {
            SpawnPoint(spawns, new Vector3(-6f, 0.1f, -21f), 0f),
            SpawnPoint(spawns, new Vector3(6f, 0.1f, 21f), 180f),
            SpawnPoint(spawns, new Vector3(6f, 0.1f, -21f), 0f),
            SpawnPoint(spawns, new Vector3(-6f, 0.1f, 21f), 180f),
        };

        var lobbyCam = new GameObject("Lobby Camera");
        lobbyCam.transform.SetPositionAndRotation(new Vector3(0f, 25f, -30f), Quaternion.Euler(40f, 0f, 0f));
        Camera cam = lobbyCam.AddComponent<Camera>();
        lobbyCam.AddComponent<AudioListener>();

        var network = new GameObject("Network");
        NetInputCollector collector = network.AddComponent<NetInputCollector>();
        Set(collector, "moveAction", ActionRef("Move"));
        Set(collector, "lookAction", ActionRef("Look"));
        Set(collector, "attackAction", ActionRef("Attack"));
        Set(collector, "crouchAction", ActionRef("Crouch"));

        NetLauncher launcher = network.AddComponent<NetLauncher>();
        Set(launcher, "playerPrefab", playerPrefab);
        Set(launcher, "lobbyCamera", cam);
        SetArray(launcher, "spawnPoints", points);

        // The lobby screen is uGUI, not the OnGUI it used to be: the Device
        // Simulator does not route input to IMGUI, so the old lobby could not
        // be clicked there at all. It builds its own canvas at runtime, so
        // there is nothing to lay out here beyond the font.
        //
        // NetLobbyUI falls back to TMP's default font when this is null, so a
        // missing asset costs the look and not the lobby.
        NetLobbyUI lobby = network.AddComponent<NetLobbyUI>();
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (font != null)
            Set(lobby, "font", font);
        else
            Debug.LogWarning(
                "NetworkArenaBuilder: LiberationSans SDF not found, so the lobby falls back to " +
                "TextMesh Pro's default font.");

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
    }

    private static Transform SpawnPoint(Transform parent, Vector3 position, float yaw)
    {
        Transform t = new GameObject("Spawn").transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return t;
    }


    /// Re-assigns the launcher's player prefab after the scene has been saved
    /// once, and re-saves if it had to. The equivalent of
    /// TestArenaBuilder.CheckSceneReferences, and for the same reason.
    ///
    /// Reloading the prefab from disk *before* building the scene is not
    /// enough, which was learned the expensive way: the reference was live
    /// when it was assigned -- the null guard above never fired -- and the
    /// scene still saved `playerPrefab: {fileID: 0}`. Until BuildScene has
    /// saved once, the freshly written prefab is not certainly imported, and
    /// a component reference taken before that point serialises as null.
    ///
    /// The symptom is worth writing down, because it looks like a networking
    /// fault and is not: NetworkRunner.Spawn throws ArgumentNullException for
    /// every player, so two peers connect and the lobby cheerfully reports
    /// "2 in" while no body ever appears and nobody can move.
    private static void RepairPlayerPrefab()
    {
        NetLauncher launcher = Object.FindAnyObjectByType<NetLauncher>();
        if (launcher == null)
        {
            Debug.LogError("NetworkArenaBuilder: no NetLauncher in the built scene, so nothing can spawn.");
            return;
        }

        var so = new SerializedObject(launcher);
        SerializedProperty property = so.FindProperty("playerPrefab");
        if (property == null)
        {
            Debug.LogError("NetworkArenaBuilder: NetLauncher has no field 'playerPrefab'.");
            return;
        }

        // Survived after all: leave it alone and do not re-save for nothing.
        if (property.objectReferenceValue != null)
            return;

        GameObject onDisk = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        NetworkObject prefab = onDisk == null ? null : onDisk.GetComponent<NetworkObject>();
        if (prefab == null)
        {
            Debug.LogError(
                $"NetworkArenaBuilder: {PrefabPath} is missing or has no NetworkObject, " +
                "so players cannot spawn.");
            return;
        }

        property.objectReferenceValue = prefab;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
        Debug.Log(
            "NetworkArenaBuilder: the player prefab reference did not survive the build, " +
            "as expected, and was repaired afterwards. The scene has been re-saved.");
    }
    /// Puts NetworkArena at index 0, not on the end.
    ///
    /// A build always starts at scene 0, so appending it meant Build And Run
    /// launched TestArena: free roam, no lobby, and nothing to do with the
    /// networking it was built to test. Testing two peers needs a build, and
    /// a build is the only way to get a second peer, so the network arena is
    /// the one that should boot. TestArena is tested in the editor, where
    /// the build order does not matter.
    ///
    /// Any existing entry is dropped first, so rebuilding does not leave a
    /// duplicate behind. To build the single-player arena instead, drag it
    /// back to the top in File > Build Settings -- rebuilding the network
    /// arena will put this in front again.
    private static void AddSceneToBuild()
    {
        EditorBuildSettingsScene[] others =
            EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToArray();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
            .Concat(others)
            .ToArray();
    }

    // ---------------------------------------------------------------- helpers

    private static InputActionReference ActionRef(string action)
    {
        InputActionReference found = AssetDatabase.LoadAllAssetsAtPath(InputPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == action);
        if (found == null)
            Debug.LogError($"NetworkArenaBuilder: no '{action}' action in {InputPath}.");
        return found;
    }

    private static Material MakeMaterial(string name, Color colour)
    {
        string path = $"{Root}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null)
            return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
            shader = Shader.Find("Standard");
        mat = new Material(shader) { color = colour };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material mat, bool keepCollider = false)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        if (!keepCollider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        if (mat != null)
            go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            Debug.LogError($"NetworkArenaBuilder: {target.GetType().Name} has no field '{field}'.");
            return;
        }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
