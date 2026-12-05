using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

public class TestArenaBuilder
{
    private const string ScenePath = "Assets/Scenes/TestArena.unity";
    private const string SettingsPath = "Assets/_Project/Settings/";
    private const string PrefabsPath = "Assets/_Project/Prefabs/";

    [MenuItem("Tools/UnityPB/Rebuild Test Arena", priority = 0)]
    public static void BuildTestArena()
    {
        try
        {
            Debug.Log("Building Test Arena...");

            // Create directories if they don't exist
            CreateDirectory(SettingsPath);
            CreateDirectory(PrefabsPath);
            CreateDirectory("Assets/Scenes/");

            // Set up layers for Body and Hitbox
            SetupLayers();

            // Create new scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "TestArena";

            // Build the arena
            BuildArena();

            // Save the scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"✓ Test Arena scene saved to {ScenePath}");
            Debug.Log("✓ Test Arena built successfully! Press Play to start.");
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Failed to build Test Arena: {e.Message}\n{e.StackTrace}");
        }
    }

    private static void CreateDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }

    private static void SetupLayers()
    {
        // Add layers 8 (Body) and 9 (Hitbox) if they don't exist
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        string[] layerNames = { "Body", "Hitbox" };
        for (int i = 0; i < layerNames.Length; i++)
        {
            int layerIndex = 8 + i;
            SerializedProperty layer = layers.GetArrayElementAtIndex(layerIndex);
            if (layer.stringValue == "")
            {
                layer.stringValue = layerNames[i];
            }
        }

        tagManager.ApplyModifiedProperties();

        // Set Body and Hitbox layers to not collide with each other
        int bodyLayer = LayerMask.NameToLayer("Body");
        int hitboxLayer = LayerMask.NameToLayer("Hitbox");

        if (bodyLayer >= 0 && hitboxLayer >= 0)
        {
            Physics.IgnoreLayerCollision(bodyLayer, hitboxLayer, true);
            Debug.Log("✓ Configured layer collision: Body and Hitbox ignore each other");
        }
    }

    private static void BuildArena()
    {
        // Create ground plane (30x50 m field)
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(30, 1, 50);
        ground.transform.position = new Vector3(0, -0.5f, 0);
        DestroyImmediate(ground.GetComponent<Collider>());
        var groundCollider = ground.AddComponent<BoxCollider>();
        groundCollider.size = new Vector3(30, 1, 50);
        var groundMat = new Material(Shader.Find("Standard")) { color = new Color(0.3f, 0.5f, 0.3f) };
        ground.GetComponent<Renderer>().material = groundMat;

        Debug.Log("✓ Created 30×50 m field");

        // Create some cover segments (simple boxes for now)
        CreateCoverSegment(new Vector3(-10, 1, 10));
        CreateCoverSegment(new Vector3(10, 1, 10));
        CreateCoverSegment(new Vector3(-10, 1, -10));
        CreateCoverSegment(new Vector3(10, 1, -10));
        CreateCoverSegment(new Vector3(0, 1, 15));

        Debug.Log("✓ Created cover segments");

        // Create spawn points
        CreateSpawnPoint("Red Spawn 1", new Vector3(-8, 0.5f, -20), 0);
        CreateSpawnPoint("Red Spawn 2", new Vector3(0, 0.5f, -20), 0);
        CreateSpawnPoint("Red Spawn 3", new Vector3(8, 0.5f, -20), 0);

        CreateSpawnPoint("Blue Spawn 1", new Vector3(-8, 0.5f, 20), 1);
        CreateSpawnPoint("Blue Spawn 2", new Vector3(0, 0.5f, 20), 1);
        CreateSpawnPoint("Blue Spawn 3", new Vector3(8, 0.5f, 20), 1);

        Debug.Log("✓ Created spawn points");

        // Create event managers
        CreateGameManagers();

        Debug.Log("✓ Test Arena built successfully");
    }

    private static void CreateCoverSegment(Vector3 position)
    {
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.name = "CoverSegment";
        cover.transform.position = position;
        cover.transform.localScale = new Vector3(2, 2, 1);
        DestroyImmediate(cover.GetComponent<Collider>());
        cover.AddComponent<BoxCollider>();

        var coverScript = cover.AddComponent<CoverSegment>();
        if (coverScript == null)
            Debug.LogWarning("CoverSegment script not found - ensure it exists in the project");

        var mat = new Material(Shader.Find("Standard")) { color = new Color(0.6f, 0.4f, 0.2f) };
        cover.GetComponent<Renderer>().material = mat;
    }

    private static void CreateSpawnPoint(string name, Vector3 position, int teamId)
    {
        GameObject spawn = new GameObject(name);
        spawn.transform.position = position;

        var spawnScript = spawn.AddComponent<SpawnPoint>();
        if (spawnScript == null)
            Debug.LogWarning($"SpawnPoint script not found on {name}");
    }

    private static void CreateGameManagers()
    {
        GameObject managerObj = new GameObject("GameManager");

        var roundMgr = managerObj.AddComponent<RoundManager>();
        var matchMgr = managerObj.AddComponent<MatchManager>();
        var debugMenu = managerObj.AddComponent<DebugMenu>();
        var debugHub = managerObj.AddComponent<DebugHub>();

        Debug.Log("✓ Created game managers");
    }
}
