using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;

public class TestArenaBuilder
{
    private const string ScenePath = "Assets/Scenes/TestArena.unity";
    private const string SettingsPath = "Assets/_Project/Settings/";
    private const string PrefabsPath = "Assets/_Project/Prefabs/";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string BotPrefabPath = "Assets/_Project/Prefabs/Bot.prefab";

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

            // Create or load prefabs
            CreatePlayerPrefab();
            CreateBotPrefab();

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

        int bodyLayer = LayerMask.NameToLayer("Body");
        int hitboxLayer = LayerMask.NameToLayer("Hitbox");

        if (bodyLayer >= 0 && hitboxLayer >= 0)
        {
            Physics.IgnoreLayerCollision(bodyLayer, hitboxLayer, true);
            Physics.IgnoreLayerCollision(hitboxLayer, hitboxLayer, true);
            Debug.Log("✓ Configured layer collision");
        }
    }

    private static void CreatePlayerPrefab()
    {
        if (File.Exists(PlayerPrefabPath))
            return;

        GameObject playerGO = new GameObject("Player");
        playerGO.layer = LayerMask.NameToLayer("Body");

        // Core components
        var charController = playerGO.AddComponent<CharacterController>();
        charController.radius = 0.3f;
        charController.height = 1.8f;

        playerGO.AddComponent<Combatant>();
        playerGO.AddComponent<Health>();
        playerGO.AddComponent<Team>();
        playerGO.AddComponent<PlayerMovement>();
        playerGO.AddComponent<PlayerLook>();
        playerGO.AddComponent<PlayerInputReader>();
        playerGO.AddComponent<PlayerStance>();
        playerGO.AddComponent<PlayerVisual>();
        playerGO.AddComponent<PlayerStateMachine>();

        // Visual mesh
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        visual.transform.SetParent(playerGO.transform);
        visual.transform.localPosition = Vector3.zero;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Standard")) { color = Color.red };
        visual.GetComponent<Renderer>().material = mat;

        // Hitbox setup
        GameObject hitboxRoot = new GameObject("Hitboxes");
        hitboxRoot.transform.SetParent(playerGO.transform);
        hitboxRoot.transform.localPosition = Vector3.zero;

        CreateHitbox(hitboxRoot, "Head", new Vector3(0, 0.7f, 0), 0.25f, HitZone.Head);
        CreateHitbox(hitboxRoot, "Torso", new Vector3(0, 0.3f, 0), 0.4f, HitZone.Torso);
        CreateHitbox(hitboxRoot, "Legs", new Vector3(0, -0.3f, 0), 0.3f, HitZone.Legs);

        var combatant = playerGO.GetComponent<Combatant>();
        combatant.GetType().GetField("hitboxRoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(combatant, hitboxRoot);
        combatant.GetType().GetField("visual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(combatant, visual);

        SavePrefab(playerGO, PlayerPrefabPath);
        Debug.Log("✓ Created Player prefab");
    }

    private static void CreateBotPrefab()
    {
        if (File.Exists(BotPrefabPath))
            return;

        GameObject botGO = new GameObject("Bot");
        botGO.layer = LayerMask.NameToLayer("Body");

        // Core components
        var charController = botGO.AddComponent<CharacterController>();
        charController.radius = 0.3f;
        charController.height = 1.8f;

        botGO.AddComponent<Combatant>();
        botGO.AddComponent<Health>();
        botGO.AddComponent<Team>();
        botGO.AddComponent<PlayerMovement>();
        botGO.AddComponent<PlayerLook>();
        botGO.AddComponent<PlayerStance>();
        botGO.AddComponent<PlayerVisual>();
        botGO.AddComponent<PlayerStateMachine>();
        botGO.AddComponent<BotBrain>();
        botGO.AddComponent<BotDecision>();
        botGO.AddComponent<BotVision>();
        botGO.AddComponent<BotHearing>();
        botGO.AddComponent<BotAim>();
        botGO.AddComponent<BotFiring>();
        botGO.AddComponent<BotCover>();

        // Visual mesh
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Visual";
        visual.transform.SetParent(botGO.transform);
        visual.transform.localPosition = Vector3.zero;
        Object.DestroyImmediate(visual.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Standard")) { color = Color.blue };
        visual.GetComponent<Renderer>().material = mat;

        // Hitbox setup
        GameObject hitboxRoot = new GameObject("Hitboxes");
        hitboxRoot.transform.SetParent(botGO.transform);
        hitboxRoot.transform.localPosition = Vector3.zero;

        CreateHitbox(hitboxRoot, "Head", new Vector3(0, 0.7f, 0), 0.25f, HitZone.Head);
        CreateHitbox(hitboxRoot, "Torso", new Vector3(0, 0.3f, 0), 0.4f, HitZone.Torso);
        CreateHitbox(hitboxRoot, "Legs", new Vector3(0, -0.3f, 0), 0.3f, HitZone.Legs);

        var combatant = botGO.GetComponent<Combatant>();
        combatant.GetType().GetField("hitboxRoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(combatant, hitboxRoot);
        combatant.GetType().GetField("visual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(combatant, visual);

        SavePrefab(botGO, BotPrefabPath);
        Debug.Log("✓ Created Bot prefab");
    }

    private static void CreateHitbox(GameObject parent, string name, Vector3 localPos, float radius, HitZone zone)
    {
        GameObject hitboxGO = new GameObject(name);
        hitboxGO.transform.SetParent(parent.transform);
        hitboxGO.transform.localPosition = localPos;

        var collider = hitboxGO.AddComponent<SphereCollider>();
        collider.radius = radius;
        collider.isTrigger = true;

        var hitbox = hitboxGO.AddComponent<Hitbox>();
        hitbox.GetType().GetProperty("Zone").SetValue(hitbox, zone);
    }

    private static void SavePrefab(GameObject go, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void BuildArena()
    {
        // Create ground plane (30x50 m field)
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(30, 1, 50);
        ground.transform.position = new Vector3(0, -0.5f, 0);
        Object.DestroyImmediate(ground.GetComponent<Collider>());
        var groundCollider = ground.AddComponent<BoxCollider>();
        groundCollider.size = new Vector3(30, 1, 50);
        var groundMat = new Material(Shader.Find("Standard")) { color = new Color(0.3f, 0.5f, 0.3f) };
        ground.GetComponent<Renderer>().material = groundMat;

        Debug.Log("✓ Created 30×50 m field");

        // Create some cover segments
        CreateCoverSegment(new Vector3(-10, 1, 10));
        CreateCoverSegment(new Vector3(10, 1, 10));
        CreateCoverSegment(new Vector3(-10, 1, -10));
        CreateCoverSegment(new Vector3(10, 1, -10));
        CreateCoverSegment(new Vector3(0, 1, 15));

        Debug.Log("✓ Created cover segments");

        // Create spawn points
        var redSpawns = new List<SpawnPoint>();
        var blueSpawns = new List<SpawnPoint>();

        redSpawns.Add(CreateSpawnPoint("Red Spawn 1", new Vector3(-8, 0.5f, -20), TeamId.Red));
        redSpawns.Add(CreateSpawnPoint("Red Spawn 2", new Vector3(0, 0.5f, -20), TeamId.Red));
        redSpawns.Add(CreateSpawnPoint("Red Spawn 3", new Vector3(8, 0.5f, -20), TeamId.Red));

        blueSpawns.Add(CreateSpawnPoint("Blue Spawn 1", new Vector3(-8, 0.5f, 20), TeamId.Blue));
        blueSpawns.Add(CreateSpawnPoint("Blue Spawn 2", new Vector3(0, 0.5f, 20), TeamId.Blue));
        blueSpawns.Add(CreateSpawnPoint("Blue Spawn 3", new Vector3(8, 0.5f, 20), TeamId.Blue));

        Debug.Log("✓ Created spawn points");

        // Load prefabs
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefabPath);

        if (playerPrefab == null || botPrefab == null)
        {
            Debug.LogError("Failed to load player or bot prefab");
            return;
        }

        // Spawn 3v3
        for (int i = 0; i < 3; i++)
        {
            // Red team: player + 2 bots
            if (i == 0)
            {
                var player = PrefabUtility.InstantiatePrefab(playerPrefab, EditorSceneManager.GetActiveScene()) as GameObject;
                player.name = "Player";
                player.transform.position = redSpawns[i].transform.position;
                player.GetComponent<Team>().SetTeam(TeamId.Red);
            }
            else
            {
                var bot = PrefabUtility.InstantiatePrefab(botPrefab, EditorSceneManager.GetActiveScene()) as GameObject;
                bot.name = $"Bot Red {i}";
                bot.transform.position = redSpawns[i].transform.position;
                bot.GetComponent<Team>().SetTeam(TeamId.Red);
            }

            // Blue team: 3 bots
            var blueBot = PrefabUtility.InstantiatePrefab(botPrefab, EditorSceneManager.GetActiveScene()) as GameObject;
            blueBot.name = $"Bot Blue {i + 1}";
            blueBot.transform.position = blueSpawns[i].transform.position;
            blueBot.GetComponent<Team>().SetTeam(TeamId.Blue);
        }

        Debug.Log("✓ Spawned 3v3 (1 player, 2 red bots, 3 blue bots)");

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
        Object.DestroyImmediate(cover.GetComponent<Collider>());
        cover.AddComponent<BoxCollider>();

        var coverScript = cover.AddComponent<CoverSegment>();
        if (coverScript == null)
            Debug.LogWarning("CoverSegment script not found");

        var mat = new Material(Shader.Find("Standard")) { color = new Color(0.6f, 0.4f, 0.2f) };
        cover.GetComponent<Renderer>().material = mat;
    }

    private static SpawnPoint CreateSpawnPoint(string name, Vector3 position, TeamId team)
    {
        GameObject spawn = new GameObject(name);
        spawn.transform.position = position;

        var spawnScript = spawn.AddComponent<SpawnPoint>();
        spawn.GetComponent<Team>().SetTeam(team);
        return spawnScript;
    }

    private static void CreateGameManagers()
    {
        GameObject managerObj = new GameObject("GameManager");

        var roundMgr = managerObj.AddComponent<RoundManager>();
        var matchMgr = managerObj.AddComponent<MatchManager>();
        var spawner = managerObj.AddComponent<Spawner>();
        var debugMenu = managerObj.AddComponent<DebugMenu>();

        Debug.Log("✓ Created game managers");
    }
}
