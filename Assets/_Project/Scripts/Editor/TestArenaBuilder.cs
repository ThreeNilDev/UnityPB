using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/*
 * Builds the playable test arena from the scripts: settings assets, the
 * player and bot prefabs, and a scene with a small field, cover, spawns,
 * a baked NavMesh and the match running.
 *
 * Runs by itself the first time the project opens without the scene, and
 * again from Tools > UnityPB > Rebuild Test Arena. Everything it makes is
 * ordinary assets, so once built they can be edited by hand and committed;
 * rebuilding overwrites them.
 */
[InitializeOnLoad]
public static class TestArenaBuilder
{
    private const string Root = "Assets/_Project";
    private const string ScenePath = Root + "/Scenes/TestArena.unity";
    private const string InputPath = Root + "/Input/PlayerControls.inputactions";
    private const string AutoBuildKey = "UnityPB.TestArenaAutoBuildTried";

    private const int BodyLayer = 8;
    private const int HitboxLayer = 9;

    static TestArenaBuilder()
    {
        if (Application.isBatchMode || SessionState.GetBool(AutoBuildKey, false))
            return;
        SessionState.SetBool(AutoBuildKey, true);
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(ScenePath))
                return;
            Build();
        };
    }

    [MenuItem("Tools/UnityPB/Rebuild Test Arena")]
    private static void RebuildFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Build();
    }

    // Bots off by default. With them on, dying means waiting out a round end,
    // which is no way to work on how the player moves. The toggle survives a
    // rebuild; the "Bots" object it switches can also just be ticked in the
    // Hierarchy, which takes effect on the next Play with no rebuild at all.
    private const string BotsMenu = "Tools/UnityPB/Spawn Bots";
    private const string BotsPref = "UnityPB.SpawnBots";

    private const string FontPath =
        "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    private static bool SpawnBots => EditorPrefs.GetBool(BotsPref, false);

    // Humanoid bodies on by default: a jointed mannequin with hitboxes on its
    // bones, so arms and legs can be shot separately. Untick to go back to
    // the capsule with three boxes per stance, which is the escape hatch if
    // the animated body misbehaves — the rest of the game does not care
    // which one it gets.
    private const string HumanoidMenu = "Tools/UnityPB/Humanoid Bodies";
    private const string HumanoidPref = "UnityPB.HumanoidBodies";

    private static bool HumanoidBodies => EditorPrefs.GetBool(HumanoidPref, true);

    [MenuItem(HumanoidMenu)]
    private static void ToggleHumanoid() => EditorPrefs.SetBool(HumanoidPref, !HumanoidBodies);

    [MenuItem(HumanoidMenu, validate = true)]
    private static bool ToggleHumanoidChecked()
    {
        Menu.SetChecked(HumanoidMenu, HumanoidBodies);
        return true;
    }

    // Made once per build and shared by the player and every bot.
    private static Avatar mannequinAvatar;
    private static RuntimeAnimatorController characterClips;
    private static Material jointMaterial;
    private static Material mannequinMaterial;

    [MenuItem(BotsMenu)]
    private static void ToggleBots() => EditorPrefs.SetBool(BotsPref, !SpawnBots);

    [MenuItem(BotsMenu, validate = true)]
    private static bool ToggleBotsChecked()
    {
        Menu.SetChecked(BotsMenu, SpawnBots);
        return true;
    }

    // Wrapped so a failure part-way through still reports usefully: main's
    // builder had this and it is the only reason the 'Zone' setter failure
    // showed up as one readable line in the Console instead of a raw throw.
    public static void Build()
    {
        try
        {
            BuildCore();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"TestArenaBuilder failed: {e.Message}{System.Environment.NewLine}{e.StackTrace}");
        }
    }

    private static void BuildCore()
    {
        EnsureFolders();
        EnsureLayer(BodyLayer, "Body");
        EnsureLayer(HitboxLayer, "Hitbox");
        // Bodies must not trip over their own hitboxes, and hitboxes never collide.
        IgnoreCollision(BodyLayer, HitboxLayer);
        IgnoreCollision(HitboxLayer, HitboxLayer);

        AssetDatabase.ImportAsset(InputPath);
        InputActionReference move = ActionRef("Move");
        InputActionReference look = ActionRef("Look");
        InputActionReference attack = ActionRef("Attack");
        InputActionReference crouch = ActionRef("Crouch");
        InputActionReference coverSelect = ActionRef("CoverSelect");
        InputActionReference jump = ActionRef("Jump");
        InputActionReference[] abilityActions =
        {
            ActionRef("Ability1"), ActionRef("Ability2"), ActionRef("Ability3"), ActionRef("Ability4"),
        };
        if (move == null || look == null || attack == null || crouch == null || coverSelect == null || jump == null)
        {
            Debug.LogError($"TestArenaBuilder: could not find Move/Look/Attack/Crouch/CoverSelect/Jump in {InputPath}.");
            return;
        }

        // Not fatal, unlike the rest: a body with no ability keys still
        // walks and shoots, and the loadout itself is wired either way.
        for (int i = 0; i < abilityActions.Length; i++)
        {
            if (abilityActions[i] == null)
                Debug.LogWarning($"TestArenaBuilder: no Ability{i + 1} action in {InputPath}, so slot {i + 1} cannot be cast.");
        }

        Material red = MakeMaterial("Red", new Color(0.85f, 0.2f, 0.2f));
        Material blue = MakeMaterial("Blue", new Color(0.2f, 0.4f, 0.9f));
        Material ground = MakeMaterial("Ground", new Color(0.35f, 0.5f, 0.3f));
        Material bunker = MakeMaterial("Bunker", new Color(0.75f, 0.7f, 0.55f));
        Material paint = MakeMaterial("Paint", new Color(1f, 0.85f, 0.1f));
        Material gun = MakeMaterial("Gun", new Color(0.15f, 0.15f, 0.15f));

        WeaponData weapon = MakeWeapon();
        WeaponData katana = MakeKatanaData();
        DamageSettings damage = MakeDamageSettings();
        CoverSettings coverSettings = MakeAsset<CoverSettings>("Settings/CoverSettings.asset");
        MatchRules rules = MakeAsset<MatchRules>("Settings/MatchRules.asset");
        StanceSettings stances = MakeStanceSettings();
        TeleportAbility teleport = MakeTeleport();
        WiredReflexesAbility wired = MakeWiredReflexes();
        GameCatalogue catalogue = MakeCatalogue(teleport, wired);

        Paintball ballPrefab = MakeBallPrefab(paint);
        GameObject splatPrefab = MakeSplatPrefab(paint);
        Button markerPrefab = MakeCoverMarkerPrefab();

        mannequinAvatar = null;
        if (HumanoidBodies)
        {
            mannequinAvatar = CharacterBuilder.MakeAvatar();
            characterClips = CharacterBuilder.MakeAnimation();
            jointMaterial = MakeBodyMaterial("Joint", new Color(0.12f, 0.12f, 0.14f));
            mannequinMaterial = MakeBodyMaterial("Mannequin", new Color(0.6f, 0.6f, 0.6f));
        }

        GameObject playerPrefab = MakeBodyPrefab("Player", true, stances, coverSettings, weapon, damage, gun, move, look, attack, crouch, coverSelect, jump, abilityActions, new AbilityData[] { teleport, wired, null, null });
        GameObject botPrefab = MakeBodyPrefab("Bot", false, stances, coverSettings, weapon, damage, gun, null, null, null, null, null, null, null, new AbilityData[4]);

        // Reload every generated prefab from disk before wiring it into the
        // scene. Two separate hazards here:
        //
        //  - references returned by SaveAsPrefabAsset go stale once the prefab
        //    is imported, and a stale one serialises as null;
        //  - a *component* reference obtained straight from LoadAssetAtPath<T>
        //    serialises as {fileID: 0} even though the component is present in
        //    the prefab, while a reference to the main GameObject asset
        //    resolves correctly. That is what left PaintballPool.prefab and
        //    CoverMarkerDisplay.markerPrefab null while SplatManager, which
        //    takes a GameObject, came out fine.
        //
        // So: Refresh first so the newly written prefabs are registered, then
        // load the main asset and take the component off that.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        GameObject ballGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Paintball"));
        GameObject markerGo = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("CoverMarker"));
        splatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Splat"));
        playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Player"));
        botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Bot"));
        ballPrefab = ballGo == null ? null : ballGo.GetComponent<Paintball>();
        markerPrefab = markerGo == null ? null : markerGo.GetComponent<Button>();

        // MatchRules is the one settings asset used after the Refresh rather
        // than before it, and it came out null in the scene while the three
        // assigned earlier (WeaponData, CoverSettings, StanceSettings) were
        // fine in the prefab. Re-resolve it from disk like the prefabs above,
        // or MatchManager.HandleRoundEnded throws on the first round end and
        // scoring never runs.
        rules = AssetDatabase.LoadAssetAtPath<MatchRules>($"{Root}/Settings/MatchRules.asset");

        // Same trap, same fix: the catalogue is made before the Refresh and
        // used after it, so the reference from MakeCatalogue would serialise
        // as null in the scene. Re-resolve it from disk.
        catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>($"{Root}/Settings/GameCatalogue.asset");
        if (ballPrefab == null || markerPrefab == null || splatPrefab == null || playerPrefab == null || botPrefab == null)
        {
            Debug.LogError("TestArenaBuilder: a generated prefab could not be loaded back, so the scene was not built.");
            return;
        }

        BuildScene(playerPrefab, botPrefab, ballPrefab, splatPrefab, markerPrefab, rules, catalogue, damage, red, blue, ground, bunker);
        CheckSceneReferences();

        AssetDatabase.SaveAssets();
        Debug.Log($"TestArenaBuilder: built {ScenePath}. Press Play.");
    }

    // ---------------------------------------------------------------- assets

    private static void EnsureFolders()
    {
        foreach (string sub in new[] { "Scenes", "Prefabs", "Settings", "Materials" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{sub}"))
                AssetDatabase.CreateFolder(Root, sub);

        // Nested, so it has to come after Settings itself exists:
        // CreateFolder makes one level at a time.
        if (!AssetDatabase.IsValidFolder($"{Root}/Settings/Abilities"))
            AssetDatabase.CreateFolder($"{Root}/Settings", "Abilities");
    }

    private static void EnsureLayer(int index, string name)
    {
        Object tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
        SerializedObject so = new SerializedObject(tagManager);
        SerializedProperty layers = so.FindProperty("layers");
        SerializedProperty slot = layers.GetArrayElementAtIndex(index);
        if (slot.stringValue == name)
            return;
        if (!string.IsNullOrEmpty(slot.stringValue))
            Debug.LogWarning($"TestArenaBuilder: layer {index} was '{slot.stringValue}', renaming to '{name}'.");
        slot.stringValue = name;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// Written to the project's physics settings, so it holds in play mode and builds.
    private static void IgnoreCollision(int a, int b)
    {
        Physics.IgnoreLayerCollision(a, b, true);
        Object dynamics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0];
        SerializedObject so = new SerializedObject(dynamics);
        SerializedProperty matrix = so.FindProperty("m_LayerCollisionMatrix");
        if (matrix == null || matrix.arraySize < 32)
            return;
        SerializedProperty rowA = matrix.GetArrayElementAtIndex(a);
        SerializedProperty rowB = matrix.GetArrayElementAtIndex(b);
        rowA.longValue &= ~(1L << b);
        rowB.longValue &= ~(1L << a);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// The reference sub-asset for a named action.
    ///
    /// Errors rather than returning a quiet null, which NetworkArenaBuilder
    /// has always done and this has not. The failure it catches is specific
    /// and happened the day the walk was added: a new action in the
    /// .inputactions JSON has no InputActionReference sub-asset until Unity
    /// has reimported the file, so a builder run in that window wires null,
    /// the reader treats a null action as "not held", and the feature is
    /// simply absent with nothing anywhere saying so.
    private static InputActionReference ActionRef(string action)
    {
        InputActionReference found = AssetDatabase.LoadAllAssetsAtPath(InputPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == action);

        if (found == null)
            Debug.LogError(
                $"TestArenaBuilder: no '{action}' action in {InputPath}. Anything wired to it "
                + "is null, which reads as a button nobody is pressing. If the action was just "
                + "added, let Unity reimport the asset and build again.");

        return found;
    }

    private static T MakeAsset<T>(string relativePath) where T : ScriptableObject
    {
        string path = $"{Root}/{relativePath}";
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
            return existing;
        T asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    /// The per-zone multipliers, shared by every body.
    ///
    /// A headshot at 2x against 100 health is the number that matters: it
    /// turns the sidearm's five torso shots into three, which is the gap
    /// that makes aiming worth doing without making a head a one-shot. Arms
    /// and legs sit below torso so that centre mass stays the thing to aim
    /// at; legs above arms because a standing body is more leg than arm and
    /// a crouched one is mostly legs.
    ///
    /// All first guesses, and all on the asset so they can be retuned in the
    /// inspector without a rebuild.
    private static DamageSettings MakeDamageSettings()
    {
        DamageSettings asset = MakeAsset<DamageSettings>("Settings/DamageSettings.asset");
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("head").floatValue = 2f;
        so.FindProperty("torso").floatValue = 1f;
        so.FindProperty("arm").floatValue = 0.75f;
        so.FindProperty("legs").floatValue = 0.85f;
        so.FindProperty("minimumDamage").floatValue = 1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    /// The marker's numbers, now including what it does when it lands.
    ///
    /// 20 damage is five torso hits or three headshots against 100 health,
    /// which is a deliberately slow kill for a test weapon: it makes zones,
    /// falloff and healing all visible in a single engagement, where a
    /// two-shot kill would hide every one of them. It is not a balance
    /// proposal — the real weapons are nine entries in the catalogue and
    /// none of them is costed yet.
    ///
    /// Full damage to 25 m and half past 60 m, with the arena about 60 m
    /// across, so crossing it is the difference between five shots and ten
    /// and falloff can actually be felt in the room it was tuned in.
    private static WeaponData MakeWeapon()
    {
        WeaponData asset = MakeAsset<WeaponData>("Settings/Marker.asset");
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("damage").floatValue = 20f;
        so.FindProperty("fullDamageRange").floatValue = 25f;
        so.FindProperty("falloffRange").floatValue = 60f;
        so.FindProperty("minimumFraction").floatValue = 0.5f;

        // The shot's own size and what it may hit. These used to be on the
        // Paintball prefab, back when the ball flew itself. They belong to the
        // weapon now that the ball is only a view, and Default-plus-Hitbox is
        // carried over exactly: a shot must pass through the Body layer, or it
        // would stop on the capsule a body walks around in and never reach the
        // hitbox that capsule encloses.
        so.FindProperty("radius").floatValue = 0.05f;
        so.FindProperty("hitLayers").intValue = (1 << 0) | (1 << HitboxLayer);
        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    /// The katana, which is the first weapon here that is not a gun.
    ///
    /// Its ballistics are left at their defaults and are simply never read:
    /// a melee weapon's trigger is refused outright by both markers, so a
    /// muzzle velocity on this asset would be a number that looks like it
    /// means something. Damage is left alone for the same reason -- there is
    /// no swing yet, and a damage figure nobody has decided is worse than an
    /// obvious default.
    ///
    /// It is NOT called Katana on the HUD by accident: the catalogue's
    /// placeholder-name rule says the source's names are development
    /// stand-ins with a proposedName to swap in, and \"Blade\" is what that
    /// entry already proposes. A katana is also an ordinary Japanese word for
    /// a sword and belongs to nobody, which is why it is safe here where
    /// Smartlink and Wired Reflexes are not.
    private static WeaponData MakeKatanaData()
    {
        WeaponData asset = MakeAsset<WeaponData>("Settings/Katana.asset");
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("kind").enumValueIndex = (int)WeaponKind.Melee;
        so.FindProperty("thirdPerson").boolValue = true;

        // The sword set, written here rather than left to be dragged on,
        // because an asset keeps its own serialised copy of every field and
        // a katana with no set wears the gun's walk without saying so.
        //
        // Only when there is one to write. This runs BEFORE the animation is
        // built on the first build of a clone -- there is no sword set yet --
        // and it is called a second time further down, after there is. So a
        // null here means "not generated yet" and never "clear it", and the
        // ordering stops being load-bearing.
        AnimatorOverrideController swordClips = CharacterBuilder.LoadSwordClips();
        if (swordClips != null)
            so.FindProperty("animationSet").objectReferenceValue = swordClips;

        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    private static StanceSettings MakeStanceSettings()
    {
        StanceSettings asset = MakeAsset<StanceSettings>("Settings/StanceSettings.asset");
        SerializedObject so = new SerializedObject(asset);
        // The body's pivot is its centre when standing, so camera heights are
        // measured from 1 m above the feet.
        SetProfile(so, "standing", 2.0f, 0.7f, 1.0f, 0.4f);
        SetProfile(so, "crouched", 1.2f, 0.0f, MoveTuning.CrouchMultiplier, 0.4f);
        SetProfile(so, "prone", 0.6f, -0.6f, 0.3f, 0.3f);
        so.FindProperty("transitionDuration").floatValue = 0.25f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    private static void SetProfile(SerializedObject so, string stance, float height, float camera, float speed, float radius)
    {
        SerializedProperty p = so.FindProperty(stance);
        p.FindPropertyRelative("colliderHeight").floatValue = height;
        p.FindPropertyRelative("cameraHeight").floatValue = camera;
        p.FindPropertyRelative("speedMultiplier").floatValue = speed;
        p.FindPropertyRelative("colliderRadius").floatValue = radius;
    }

    /// The first ability, and the proof the essence path works end to end.
    ///
    /// The numbers are first guesses against a 100-point pool refilling at
    /// 12 a second: 20 a cast is five casts from full and one back roughly
    /// every second and a half. Quick enough to cross the building with,
    /// slow enough that spending it is a decision. They are on the asset
    /// precisely so they can be retuned without touching code.
    private static TeleportAbility MakeTeleport()
    {
        TeleportAbility asset = MakeAsset<TeleportAbility>("Settings/Abilities/Teleport.asset");
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("displayName").stringValue = "Teleport";
        so.FindProperty("kind").enumValueIndex = (int)AbilityKind.Magic;
        so.FindProperty("essenceCost").floatValue = 20f;
        so.FindProperty("essenceInvested").floatValue = 0f;
        so.FindProperty("essenceLocked").floatValue = 0f;
        so.FindProperty("assignedRegenScale").floatValue = 1f;
        so.FindProperty("sustained").boolValue = false;
        so.FindProperty("duration").floatValue = 0f;
        so.FindProperty("distance").floatValue = 8f;
        so.FindProperty("minimumDistance").floatValue = 2f;
        so.FindProperty("stepBack").floatValue = 0.5f;
        so.FindProperty("probeShrink").floatValue = 0.9f;
        so.FindProperty("maxDrop").floatValue = 500f;
        so.FindProperty("exitSpeed").floatValue = 9f;
        so.FindProperty("climbBias").floatValue = 1f;
        so.FindProperty("blockers").intValue = 1 << 0;
        so.FindProperty("look").enumValueIndex = (int)AbilityLook.Blink;
        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    /// The second ability, and the one that proves the lock path: it costs
    /// nothing in essence to use and 25 of the pool to merely carry, so a
    /// body holding it has 75 to work with and Teleport goes from five casts
    /// to three. That is the trade the whole model is built around, and until
    /// this existed no asset exercised it.
    ///
    /// The surge is paid for in health, not essence: 15 the moment it
    /// starts, which is the wiki's "somewhat less than a single pistol
    /// shot" against a marker that does 20. It runs 5 seconds and ends
    /// itself — a one-off payment needs a duration, or it buys a permanent
    /// boost for 15 health. The 5 is the only number here nobody sourced.
    /// essenceInvested is 0 because the 20 that used to be there was a
    /// placeholder for exactly this cost, put in while Health was still a
    /// hit counter.
    private static WiredReflexesAbility MakeWiredReflexes()
    {
        WiredReflexesAbility asset = MakeAsset<WiredReflexesAbility>("Settings/Abilities/WiredReflexes.asset");
        SerializedObject so = new SerializedObject(asset);
        so.FindProperty("displayName").stringValue = "Wired Reflexes";
        so.FindProperty("kind").enumValueIndex = (int)AbilityKind.Tech;
        so.FindProperty("essenceCost").floatValue = 0f;
        so.FindProperty("essenceInvested").floatValue = 0f;
        so.FindProperty("essenceLocked").floatValue = 25f;
        so.FindProperty("assignedRegenScale").floatValue = 1f;
        so.FindProperty("sustained").boolValue = true;
        so.FindProperty("passiveSpeedScale").floatValue = 1.15f;
        so.FindProperty("passiveJumpScale").floatValue = 1.08f;
        so.FindProperty("surgeSpeedScale").floatValue = 1.25f;
        so.FindProperty("surgeJumpScale").floatValue = 1.12f;
        so.FindProperty("surgeHealthCost").floatValue = 15f;
        so.FindProperty("duration").floatValue = 5f;
        so.FindProperty("look").enumValueIndex = (int)AbilityLook.Surge;
        so.ApplyModifiedPropertiesWithoutUndo();
        return asset;
    }

    /// The catalogue: everything the game is meant to offer, built or not.
    ///
    /// **The names on the cards are the source's own, as a development
    /// placeholder. Chris decided this on 2026-12-06** — over my objection,
    /// which is recorded in CLAUDE.md along with the decision — because
    /// nothing here has real art yet and "Strangle" says what it does in a
    /// way "Bindweed" does not. He is right about that, and I had made it
    /// worse by choosing evocative names when the source's are mostly plain
    /// descriptions: Teleport, Resurrect, Summon, Smoke, Gust and Glider are
    /// ordinary words, which is exactly why they read at a glance.
    ///
    /// So every entry also carries `proposedName`, which is the original to
    /// swap in. That is the whole point of having both: the rename is a
    /// column swap rather than twelve naming decisions taken again, and the
    /// list of what still has to change is data rather than a memory. The
    /// menu's footer says the names are placeholders, so they cannot ship by
    /// being forgotten.
    ///
    /// Three of these are the ones that actually matter: **Smartlink** and
    /// **Wired Reflexes** are Shadowrun's own coinages from the tabletop
    /// game, and **Tree of Life** has a character of its own. The rest are
    /// words nobody owns. What is recognisable is the *set* — the same twelve
    /// names, in the same two categories, in the same menu — so it is the set
    /// that has to change, not each word.
    ///
    /// Nothing planned is given a price. The manual has no ability costs in
    /// it and inventing some here would put numbers on screen that no design
    /// decision stands behind; "not costed" is the true answer and a more
    /// useful one, because it says where the balance work is.
    private static GameCatalogue MakeCatalogue(AbilityData teleport, AbilityData wired)
    {
        CatalogueEntry[] entries =
        {
            // ---- weapons. Generic categories, so nothing here was ever an
            // originality problem: every shooter has a shotgun. Weights
            // matter because two of the four types have traits that only
            // exist if heavy weapons do.
            Entry("Pistol", "Sidearm", CatalogueTab.Weapons, GlyphShape.Pistol, BuildStatus.Partial,
                "Free and always carried. Weak, accurate enough, and the thing you fall back on.",
                "The one weapon that exists, and the only one costed: 20 damage, full to 25 m, half past 60 m. "
                + "Missing a magazine and a reload, and it is one gun standing in for nine."),
            Entry("SMG", "", CatalogueTab.Weapons, GlyphShape.Smg, BuildStatus.Planned,
                "High rate of fire, poor accuracy. Close work.",
                "No weapon loadout model: one Marker, one WeaponData."),
            Entry("Rifle", "", CatalogueTab.Weapons, GlyphShape.Rifle, BuildStatus.Planned,
                "Semi-automatic, one zoom step. The reliable middle distance.",
                "Needs zoom, spread and per-weapon damage."),
            Entry("Shotgun", "", CatalogueTab.Weapons, GlyphShape.Shotgun, BuildStatus.Planned,
                "Lethal inside a few metres and almost useless past them.",
                "Needs range falloff, which arrives with 100 HP."),
            Entry("Sniper Rifle", "Marksman Rifle", CatalogueTab.Weapons, GlyphShape.Scoped, BuildStatus.Planned,
                "Two zoom steps, and it cannot fire unscoped — raise it or swing it.",
                "Needs zoom and a melee fallback. The constraint is the point: equipment that limits you rather than scaling."),
            Entry("Minigun", "Autocannon", CatalogueTab.Weapons, GlyphShape.Triple, BuildStatus.Planned,
                "Enormous rate of fire after a spin-up, and heavy enough to cost you your mobility.",
                "Needs weapon weight, without which the Troll's trait does not exist."),
            Entry("Rocket Launcher", "Launcher", CatalogueTab.Weapons, GlyphShape.Tube, BuildStatus.Planned,
                "Area damage, slow reload, expensive ammunition.",
                "Needs area damage and a reload model."),
            Entry("Katana", "Blade", CatalogueTab.Weapons, GlyphShape.Blade, BuildStatus.Planned,
                "Moderate from the front, decisive from behind: a hit in the back bleeds out.",
                "Needs a swing arc, a damage-over-time path and the downed state."),
            Entry("Grenade", "", CatalogueTab.Weapons, GlyphShape.Grenade, BuildStatus.Planned,
                "A small blast, thrown. Comes in pairs and does not take the weapon slot.",
                "Needs a throwable with area damage. PaintballPool is the pooling pattern to copy."),

            // ---- magic. Spends on each use, and some holds more while it
            // runs. The summaries are written from the mechanics rather than
            // copied, so they are ours even while the names are not.
            Entry("Teleport", "", CatalogueTab.Magic, GlyphShape.Arrow, BuildStatus.Built,
                "Eight metres the way you are already moving, straight through whatever is in the way. "
                + "Cast airborne it goes up, crouched it goes down, which makes it traversal rather than a dodge.",
                "Refuses when there is nowhere to land rather than charging you for nothing.",
                teleport),
            Entry("Resurrect", "Revive", CatalogueTab.Magic, GlyphShape.Cross, BuildStatus.Planned,
                "Brings a downed teammate back. Needs their body, so clearing bodies is how you stop it. "
                + "Holds essence while it runs.",
                "No downed state, no bleed-out and no bodies: elimination is immediate and final."),
            Entry("Tree of Life", "Heal Totem", CatalogueTab.Magic, GlyphShape.Tree, BuildStatus.Planned,
                "A placed source that heals anyone standing near it, enemies included, until it is spent. "
                + "It is solid, so it is cover, and it can be shot.",
                "No healing of any kind exists. With no passive regen decided, abilities and pickups are the only route to it."),
            Entry("Strangle", "Snare", CatalogueTab.Magic, GlyphShape.Spikes, BuildStatus.Planned,
                "Thrown at the feet: holds anyone caught and drains health and essence. Breaks under fire. "
                + "Holds essence while it runs.",
                "Nothing can be drained and no ability denies ground yet."),
            Entry("Summon", "Sentry", CatalogueTab.Magic, GlyphShape.Figure, BuildStatus.Planned,
                "A construct that holds ground and fights until it dies — and breaks off to attack any other "
                + "construct, including a friendly one. Holds essence while it runs.",
                "No AI anyone owns. BotBrain is the obvious base."),
            Entry("Smoke", "Cloak", CatalogueTab.Magic, GlyphShape.Cloud, BuildStatus.Planned,
                "While it holds you take no weapon or fall damage and cannot be scanned. It ends when the essence "
                + "does, and leaves you a moment with no weapons and no abilities at all.",
                "No vision denial and no invulnerability window. BotVision would have to respect it."),
            Entry("Gust", "Shove", CatalogueTab.Magic, GlyphShape.Wind, BuildStatus.Planned,
                "Shoves a body backwards — lethal next to a drop. Swats grenades aside, lifts your own glide and "
                + "collapses theirs.",
                "Nothing pushes anything. Needs an impulse the CharacterController respects."),

            // ---- tech. Costs nothing to use and holds essence for as long
            // as it is merely carried, which is the trade the whole model
            // rests on.
            Entry("Wired Reflexes", "Reflex Boost", CatalogueTab.Tech, GlyphShape.Bolt, BuildStatus.Partial,
                "Carried, it makes you faster and raises your jump, and holds a quarter of your pool for the privilege. "
                + "Surging pushes both further for five seconds and costs 15 health up front; at low health it kills you.",
                "Faster reload needs a magazine model, and the katana deflect needs a katana. "
                + "The HUD tile cannot show a price paid in health.",
                wired),
            Entry("Smartlink", "Laser Sight", CatalogueTab.Tech, GlyphShape.Reticle, BuildStatus.Planned,
                "A laser sight: tighter grouping, zoom on any weapon, and it will not let you fire on a teammate. "
                + "The enemy can see the beam.",
                "Needs spread, zoom and friendly-fire rules — and there is no friendly fire at all yet."),
            Entry("Enhanced Vision", "Scan", CatalogueTab.Tech, GlyphShape.Radar, BuildStatus.Planned,
                "A pulse that shows every body through walls out to sixty metres, and tells each of them they were "
                + "swept, and by whom.",
                "Needs a through-wall overlay. Smoke has to defeat it, so the two want building together."),
            Entry("Glider", "Glide", CatalogueTab.Tech, GlyphShape.Wing, BuildStatus.Planned,
                "Glide a short way, and land from any height without hurt.",
                "Needs fall damage to be worth having. PlayerMovement.LastFallDistance is already there to tune against."),
            Entry("AntiMagic Generator", "Magic Jammer", CatalogueTab.Tech, GlyphShape.Cancel, BuildStatus.Planned,
                "A charge that swallows every magic in its reach, breaks constructs and drains essence. "
                + "Holds none of your own pool, which makes it the cheapest thing to carry.",
                "Nothing to suppress yet. It is the hard counter the other abilities need, so it comes after them."),

            // ---- types. Four shapes of player rather than four stat lines.
            // Chris chose these names, which supersede CLAUDE.md's drafts;
            // the archetypes are unchanged and the mapping is in the gap doc.
            // The glyphs differ in build rather than in detail, because how
            // big a target each one is happens to be the real difference.
            Entry("Human", "", CatalogueTab.Types, GlyphShape.BodyMedium, BuildStatus.Planned,
                "The reference, in every number. Takes a larger cut of the round payout, so trading evenly comes "
                + "out ahead across a match — the only advantage here that compounds instead of resolving in a firefight.",
                "Needs MetatypeData and an economy. The right one to build first as the control case."),
            Entry("Dwarf", "", CatalogueTab.Types, GlyphShape.BodySmall, BuildStatus.Planned,
                "Small, hard to hit low down, slower. Siphons essence from anyone nearby, teammates included, and "
                + "from enemy constructs. Largest pool, slowest natural regen, so it has to keep feeding.",
                "Needs MetatypeData and per-type hitbox scale, which is a real change to MakeBodyPrefab."),
            Entry("Elf", "", CatalogueTab.Types, GlyphShape.BodySlim, BuildStatus.Planned,
                "Lowest health, fastest in every stance and fastest in and out of cover. Converts essence to health "
                + "once out of fire — but a heavy weapon cancels the speed entirely, so it has to give up firepower to be an Elf.",
                "Needs MetatypeData, 100 HP and weapon weight. Tune last: a fast fragile type in a game with strong cover "
                + "is either oppressive or useless with very little in between."),
            Entry("Troll", "", CatalogueTab.Types, GlyphShape.BodyLarge, BuildStatus.Planned,
                "Most health, biggest target, poor mobility. Hardens on command at the cost of essence and more speed, "
                + "and carries the heavy weapons nobody else can.",
                "Needs MetatypeData, weapon weight and melee. Smallest pool, so the armour cannot be held long."),
        };

        GameCatalogue catalogue = MakeAsset<GameCatalogue>("Settings/GameCatalogue.asset");
        SerializedObject so = new SerializedObject(catalogue);
        SerializedProperty list = Prop(so, "entries");
        list.arraySize = entries.Length;

        for (int i = 0; i < entries.Length; i++)
        {
            CatalogueEntry entry = entries[i];
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("displayName").stringValue = entry.displayName;
            element.FindPropertyRelative("proposedName").stringValue = entry.proposedName;
            element.FindPropertyRelative("tab").enumValueIndex = (int)entry.tab;
            element.FindPropertyRelative("glyph").enumValueIndex = (int)entry.glyph;
            element.FindPropertyRelative("status").enumValueIndex = (int)entry.status;
            element.FindPropertyRelative("summary").stringValue = entry.summary;
            element.FindPropertyRelative("gap").stringValue = entry.gap;
            element.FindPropertyRelative("ability").objectReferenceValue = entry.ability;
            element.FindPropertyRelative("plannedCost").floatValue = entry.plannedCost;
            element.FindPropertyRelative("plannedReserve").floatValue = entry.plannedReserve;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return catalogue;
    }

    /// One row, so the list above reads as a list rather than as twenty-five
    /// object initialisers. `proposedName` may be empty, which means the name
    /// on the card is already one we are happy with — every weapon but five,
    /// and all four types.
    private static CatalogueEntry Entry(
        string displayName, string proposedName, CatalogueTab tab, GlyphShape glyph, BuildStatus status,
        string summary, string gap, AbilityData ability = null, float cost = 0f, float reserve = 0f) =>
        new CatalogueEntry
        {
            displayName = displayName,
            proposedName = proposedName,
            tab = tab,
            glyph = glyph,
            status = status,
            summary = summary,
            gap = gap,
            ability = ability,
            plannedCost = cost,
            plannedReserve = reserve,
        };
    /// A body material: the same as MakeMaterial but on Chris's dissolve
    /// shader, so BodyDissolve has something to drive when a teleport lands.
    ///
    /// The shader is assigned on every build and not only at creation, unlike
    /// MakeMaterial below. These materials already exist on Standard from
    /// every previous build, so a load-and-return would leave them there and
    /// the dissolve would silently never happen -- the same shape of mistake
    /// as a prefab keeping its own serialised copy of a field.
    ///
    /// Falls back to leaving the material alone if the shader is missing,
    /// which in practice means it failed to compile: better a body that looks
    /// as it did yesterday than a magenta one.
    private static Material MakeBodyMaterial(string name, Color colour)
    {
        string path = $"{Root}/Materials/{name}.mat";
        Shader dissolve = Shader.Find("UnityPB/Dissolve");

        if (dissolve == null)
        {
            Debug.LogWarning(
                "TestArenaBuilder: no UnityPB/Dissolve shader, so bodies keep their old material " +
                "and teleports will not dissolve. Check the console for a compile error in " +
                "Assets/_Project/Shaders/Dissolve.shader -- a shader that fails to compile is not found.");
            return MakeMaterial(name, colour);
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(dissolve);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != dissolve)
        {
            mat.shader = dissolve;
        }

        mat.color = colour;

        // Written every build rather than left to the shader's defaults,
        // because these materials existed before these properties did and a
        // material keeps its own serialised copy of every value -- the same
        // trap the crouch speed fell into.
        //
        // Wider and more sparkly than the port arrived with. Chris, on the
        // original: "maybe we can add a glow to the dissolve". The edge does
        // glow, in HDR, and this project has no bloom pass to make anything
        // of that -- so the lever that is left is how much of the body is
        // burning at once, and 0.12 of it for 0.3 seconds is not enough to
        // see. The light AbilityEffects throws is the other half of the
        // answer.
        mat.SetFloat("_EdgeWidth", 0.22f);
        mat.SetFloat("_Sparkle", 1f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeMaterial(string name, Color colour)
    {
        string path = $"{Root}/Materials/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
                shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = colour;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static string PrefabPath(string name) => $"{Root}/Prefabs/{name}.prefab";

    // Verifies the three prefab references that have come out null before,
    // repairs any that did, and re-saves the scene if it had to. This runs
    // after BuildScene has already saved once, by which point the generated
    // prefabs are certainly imported, so a reference taken here resolves even
    // when the one taken mid-build did not.
    private static void CheckSceneReferences()
    {
        bool repaired = false;
        repaired |= Repair(Object.FindAnyObjectByType<PaintballPool>(), "prefab",
            () => LoadComponent<Paintball>("Paintball"), "Paintball Pool prefab");
        repaired |= Repair(Object.FindAnyObjectByType<CoverMarkerDisplay>(), "markerPrefab",
            () => LoadComponent<Button>("CoverMarker"), "Cover Marker prefab");
        repaired |= Repair(Object.FindAnyObjectByType<SplatManager>(), "splatPrefab",
            () => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath("Splat")), "Splat prefab");
        repaired |= Repair(Object.FindAnyObjectByType<MatchManager>(), "rules",
            () => AssetDatabase.LoadAssetAtPath<MatchRules>($"{Root}/Settings/MatchRules.asset"), "Match rules");
        repaired |= Repair(Object.FindAnyObjectByType<BuyMenu>(), "catalogue",
            () => AssetDatabase.LoadAssetAtPath<GameCatalogue>($"{Root}/Settings/GameCatalogue.asset"), "Game catalogue");

        if (!repaired)
            return;

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        Debug.LogWarning(
            "TestArenaBuilder: one or more prefab references did not survive the build and " +
            "were repaired afterwards; the scene has been re-saved.");
    }

    private static T LoadComponent<T>(string prefabName) where T : Component
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(prefabName));
        return go == null ? null : go.GetComponent<T>();
    }

    // True when it had to write the reference.
    private static bool Repair(Object target, string field, System.Func<Object> load, string label)
    {
        if (target == null)
        {
            Debug.LogError($"TestArenaBuilder: nothing in the scene holds {label}.");
            return false;
        }

        SerializedProperty p = new SerializedObject(target).FindProperty(field);
        if (p == null)
        {
            Debug.LogError($"TestArenaBuilder: {target.GetType().Name} has no serialized field '{field}'.");
            return false;
        }
        if (p.objectReferenceValue != null)
            return false;

        Object value = load();
        if (value == null)
        {
            Debug.LogError($"TestArenaBuilder: {label} is null and the asset could not be loaded to repair it.", target);
            return false;
        }

        SerializedObject so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);

        if (new SerializedObject(target).FindProperty(field).objectReferenceValue == null)
        {
            Debug.LogError($"TestArenaBuilder: {label} would not accept a reference even on the repair pass.", target);
            return false;
        }

        Debug.Log($"TestArenaBuilder: repaired {label}.");
        return true;
    }

    private static GameObject SavePrefab(GameObject go, string name)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(name));
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static Paintball MakeBallPrefab(Material paint)
    {
        GameObject go = Primitive(PrimitiveType.Sphere, "Paintball", null, Vector3.zero, Vector3.one * 0.1f, paint);
        Paintball ball = go.AddComponent<Paintball>();
        return SavePrefab(go, "Paintball").GetComponent<Paintball>();
    }

    private static GameObject MakeSplatPrefab(Material paint)
    {
        GameObject go = Primitive(PrimitiveType.Quad, "Splat", null, Vector3.zero, Vector3.one, paint);
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return SavePrefab(go, "Splat");
    }

    private static Button MakeCoverMarkerPrefab()
    {
        GameObject go = new GameObject("CoverMarker", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(80f, 80f);
        Image image = go.GetComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.6f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;

        // No colour transition: CoverMarkerDisplay owns this Image's colour,
        // because it tints the marker the crosshair has picked out. Selectable
        // would fight it, pushing normalColor (opaque white by default) on
        // every enable and overwriting both the tint and the alpha authored
        // just above.
        button.transition = Selectable.Transition.None;

        return SavePrefab(go, "CoverMarker").GetComponent<Button>();
    }

    // ---------------------------------------------------------------- bodies

    /// One body, used for the human and the bots. The pivot is the centre of
    /// the standing capsule, which PlayerStance and PlayerMovement assume.
    private static GameObject MakeBodyPrefab(
        string name, bool human, StanceSettings stances, CoverSettings coverSettings, WeaponData weapon, DamageSettings damage, Material gunMat,
        InputActionReference move, InputActionReference look, InputActionReference attack, InputActionReference crouch,
        InputActionReference coverSelect, InputActionReference jump,
        InputActionReference[] abilityActions, AbilityData[] abilities)
    {
        GameObject root = new GameObject(name);

        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = 2f;
        controller.radius = 0.4f;
        controller.center = Vector3.zero;

        // Visual: either a unit capsule, which PlayerVisual rescales to match
        // the controller, or the jointed mannequin, which CharacterAnimator
        // keeps on the floor and the animation bends.
        bool humanoid = HumanoidBodies && mannequinAvatar != null;
        GameObject visual;

        // The imported character wins over the mannequin wherever there is
        // one, and the mannequin stays as the fallback rather than being
        // deleted: a fresh clone has no model file, and Tools > UnityPB >
        // Humanoid Bodies still has to be able to go back to the capsule.
        //
        // capsuleBottom is -half the controller height. The model root goes
        // wherever its own soles land there, which MakeCharacter measures --
        // the mannequin's -1.08 is a fact about the mannequin's foot boxes
        // and is 8 cm too low for a model whose origin is already its soles.
        bool imported = false;
        float feetDrop = -1.08f;

        if (humanoid)
        {
            visual = CharacterBuilder.MakeCharacter(
                root.transform, human, HitboxLayer, characterClips,
                -0.5f * controller.height, out feetDrop, mannequinMaterial);
            imported = visual != null;
        }
        else
        {
            visual = null;
        }

        if (humanoid && !imported)
        {
            visual = CharacterBuilder.MakeMannequin(root.transform, mannequinMaterial, jointMaterial, human, HitboxLayer, mannequinAvatar, characterClips);
            feetDrop = -1.08f;
        }

        if (humanoid)
        {
            // Where CharacterAnimator will put it, so the prefab looks right
            // in the editor and not only in Play.
            visual.transform.localPosition = new Vector3(0f, feetDrop, 0f);
        }
        else
        {
            visual = Primitive(PrimitiveType.Capsule, "Visual", root.transform, Vector3.zero, Vector3.one, null);
        }

        Transform pivot = Child("CameraPivot", root.transform, new Vector3(0f, 0.7f, 0f));

        // The camera hangs off the pivot rather than being the pivot, so that
        // ViewPerspective can slide it back for a third-person look without
        // fighting PlayerLook, which owns the pivot's own position. The
        // networked body has always been built this way; this is TestArena
        // catching up, so one component can drive both.
        //
        // The gun arm stays on the pivot, not on the camera: it is held at the
        // eyes whatever the camera is doing, and the muzzle under it is where
        // shots come from. ViewPerspective hides its renderers instead.
        Transform cameraMount = Child("View Camera", pivot, Vector3.zero);
        Transform gunArm = Child("GunArm", pivot, new Vector3(0.25f, -0.2f, 0.3f));
        GameObject gunModel = Primitive(PrimitiveType.Cube, "Viewmodel", gunArm, new Vector3(0f, 0f, 0.25f), new Vector3(0.08f, 0.1f, 0.5f), gunMat);
        // The muzzle hangs off the PIVOT and is CENTRED, not off the gun arm.
        //
        // Chris, after shooting the range dummy: "the way the gun is at the
        // moment doesnt fire near the aim ... even from a close distance i had
        // to aim quite a bit left of the target." It was a child of the gun
        // arm, which sits 0.25 m to the right of the eyes, and a shot takes
        // the muzzle ROTATION -- which the gun arm does not change -- so every
        // shot flew parallel to the view from a quarter of a metre to its
        // right and stayed exactly that far off the crosshair at every range.
        // A constant error, which is why closing the distance did not help.
        // On a 0.6 m torso it is 42% of the width and more than half a head.
        //
        // NetMarker.muzzleOffset was centred for this exact reason on
        // 2026-12-07 and its tooltip has said so ever since; TestArena simply
        // never caught up. Same numbers as that one now, so the two bodies
        // shoot from the same place relative to the eyes.
        //
        // The cost, and it is the whole cost: the ball leaves the middle of
        // the view rather than the barrel of the placeholder cube. The
        // networked body has looked like that for three weeks without anyone
        // minding, and at 60 m/s the ball is clear of the frame in a frame or
        // two. Putting it back on the barrel means converging the shot on
        // what the camera is pointing at instead -- which is the real answer,
        // and is also what third person needs, and is a protocol bump.
        Transform muzzle = Child("Muzzle", pivot, new Vector3(0f, -0.1f, 0.45f));

        // Hitboxes. On the mannequin they are already on its bones, and the
        // model itself is the root that is switched off when the body is out,
        // so the pose moves them and there are no stance sets to swap. On the
        // capsule, one set per stance, swapped by PlayerStance. Feet are at
        // y = -1 in this space.
        Transform hitboxRoot = humanoid ? visual.transform : Child("Hitboxes", root.transform, Vector3.zero);
        GameObject standing = null, crouched = null, prone = null;
        if (!humanoid)
        {
            standing = Child("Standing", hitboxRoot, Vector3.zero).gameObject;
            HitboxBox(standing.transform, HitZone.Legs, new Vector3(0f, -0.55f, 0f), new Vector3(0.5f, 0.9f, 0.4f));
            HitboxBox(standing.transform, HitZone.Torso, new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.7f, 0.4f));
            HitboxSphere(standing.transform, HitZone.Head, new Vector3(0f, 0.75f, 0f), 0.15f);
            crouched = Child("Crouched", hitboxRoot, Vector3.zero).gameObject;
            HitboxBox(crouched.transform, HitZone.Legs, new Vector3(0f, -0.8f, 0.1f), new Vector3(0.5f, 0.4f, 0.6f));
            HitboxBox(crouched.transform, HitZone.Torso, new Vector3(0f, -0.35f, 0f), new Vector3(0.6f, 0.5f, 0.4f));
            HitboxSphere(crouched.transform, HitZone.Head, new Vector3(0f, 0.05f, 0f), 0.15f);
            prone = Child("Prone", hitboxRoot, Vector3.zero).gameObject;
            HitboxBox(prone.transform, HitZone.Legs, new Vector3(0f, -0.85f, -0.7f), new Vector3(0.5f, 0.3f, 0.9f));
            HitboxBox(prone.transform, HitZone.Torso, new Vector3(0f, -0.8f, 0.1f), new Vector3(0.6f, 0.35f, 0.7f));
            HitboxSphere(prone.transform, HitZone.Head, new Vector3(0f, -0.75f, 0.6f), 0.15f);
        }

        PlayerMovement movement = root.AddComponent<PlayerMovement>();

        // Written rather than left to the field initialisers, which is what
        // this did until 2026-12-30. AddComponent in edit mode does run them,
        // so it happened to work -- but only because this prefab is rebuilt
        // from nothing every time. The moment one is not, a prefab keeps its
        // own serialised copy of every field and a changed default does
        // nothing to it, which is exactly how crouchSpeedMultiplier sat at 0.5
        // while the code said 0.6. NetworkArenaBuilder has always written its
        // half explicitly; this is the other half.
        Set(movement, "moveSpeed", MoveTuning.Speed);
        Set(movement, "groundAcceleration", MoveTuning.GroundAcceleration);
        Set(movement, "groundFriction", MoveTuning.GroundFriction);
        Set(movement, "airAcceleration", MoveTuning.AirAcceleration);
        Set(movement, "jumpSpeed", MoveTuning.JumpSpeed);
        Set(movement, "riseGravity", MoveTuning.RiseGravity);
        Set(movement, "fallGravity", MoveTuning.FallGravity);
        Set(movement, "cutGravity", MoveTuning.CutGravity);

        PlayerLook playerLook = root.AddComponent<PlayerLook>();
        Set(playerLook, "cameraPivot", pivot);
        Set(playerLook, "baseCameraOffset", new Vector3(0f, 0.7f, 0f));

        PlayerStance stance = root.AddComponent<PlayerStance>();
        Set(stance, "settings", stances);
        Set(stance, "movement", movement);
        Set(stance, "look", playerLook);
        SetMask(stance, "headroomBlockers", 1 << 0);
        Set(stance, "standingHitboxes", standing);
        Set(stance, "crouchedHitboxes", crouched);
        Set(stance, "proneHitboxes", prone);

        if (!humanoid)
        {
            PlayerVisual playerVisual = root.AddComponent<PlayerVisual>();
            Set(playerVisual, "visual", visual.transform);
            Set(playerVisual, "hitboxRoot", hitboxRoot);
        }

        Combatant combatant = root.AddComponent<Combatant>(); // adds Health and Team
        Set(combatant, "hitboxRoot", hitboxRoot.gameObject);
        Set(combatant, "visual", visual);

        // Health is 100 points now rather than a hit counter, so both of
        // these have to be written: maxHealth because the prefabs on disk
        // still carry the old maxHits, and the settings asset because a
        // reference cannot be set by a field initialiser.
        Health health = root.GetComponent<Health>();
        Set(health, "maxHealth", 100f);
        Set(health, "damage", damage);

        Marker marker = root.AddComponent<Marker>();
        Set(marker, "data", weapon);
        Set(marker, "muzzle", muzzle);
        Set(marker, "owner", root);
        // "pool" is a scene object, wired on each instance.

        // What this body carries. Every body gets both, bots included, for
        // the same reason every body gets ability slots: handing a bot a
        // katana later should be a decision rather than a rebuild. Nothing
        // but PlayerInputReader presses swap, so a bot simply keeps the gun.
        WeaponSlots slots = root.AddComponent<WeaponSlots>();
        SetArray(slots, "weapons", new Object[] { weapon, MakeKatanaData() });
        Set(slots, "startIndex", 0);
        Set(marker, "slots", slots);

        // The first-person half: the gun cube is put away when the katana is
        // out. There is deliberately no first-person katana. Holding it pulls
        // the camera behind the shoulder, and ViewPerspective switches off
        // every renderer in the first-person view on its way out, so a katana
        // built here would be hidden exactly when it is wanted. The one on
        // the body below is the one you see.
        WeaponViews armViews = gunArm.gameObject.AddComponent<WeaponViews>();
        Set(armViews, "slots", slots);
        SetArray(armViews, "models", new Object[] { gunModel, null });

        // The third-person half, on the body's own right hand, so it is
        // animated by whatever poses the arm and seen by everybody. The
        // component goes on the HAND and not on the katana: a component on
        // the thing it deactivates cannot switch it back on, which is the
        // trap the casting hand's dissolve already walked into once.
        Transform swordHand = humanoid ? CharacterBuilder.FindBone(visual, "RightHand") : null;
        if (swordHand != null)
        {
            Transform katanaModel = CharacterBuilder.MakeKatana(
                swordHand, MakeMaterial("Blade", new Color(0.78f, 0.8f, 0.84f)), gunMat);
            WeaponViews bodyViews = swordHand.gameObject.AddComponent<WeaponViews>();
            Set(bodyViews, "slots", slots);
            SetArray(bodyViews, "models", new Object[] { null, katanaModel.gameObject });
        }
        else if (humanoid)
        {
            Debug.LogWarning(
                $"TestArenaBuilder: no RightHand bone on {name}, so the katana has no model. "
                    + "CharacterBuilder.Bones has been renamed, or the mannequin did not build.");
        }

        PlayerStateMachine machine = root.AddComponent<PlayerStateMachine>();
        Set(machine, "movement", movement);
        Set(machine, "marker", marker);
        Set(machine, "look", playerLook);
        Set(machine, "stance", stance);
        Set(machine, "coverSettings", coverSettings);
        Set(machine, "combatant", combatant);

        // Every body carries a pool and a set of slots, bots included, so
        // that giving a bot an ability later is assigning one rather than
        // rebuilding the prefab. What is in the slots is the caller's call.
        Essence essence = root.AddComponent<Essence>();

        // The adapter between the abilities and this kind of body. Every
        // reference the loadout used to hold now hangs off here, which is
        // what lets the loadout and the ability assets be the same on the
        // networked body, where not one of these four components exists.
        PlayerAbilityBody abilityBody = root.AddComponent<PlayerAbilityBody>();
        Set(abilityBody, "movement", movement);
        Set(abilityBody, "stance", stance);
        Set(abilityBody, "look", playerLook);
        Set(abilityBody, "stateMachine", machine);
        Set(abilityBody, "combatant", combatant);

        AbilityLoadout loadout = root.AddComponent<AbilityLoadout>();
        Set(loadout, "essence", essence);
        SetArray(loadout, "slots", abilities);

        // What a cast looks like. On every body, not just the player's: a
        // bot's teleport should read from across the field for the same
        // reason yours should, and it is the only way to see the effect from
        // outside without a second machine.
        AbilityEffects effects = root.AddComponent<AbilityEffects>();
        Set(effects, "loadout", loadout);
        Set(effects, "lineMaterial", EffectAssets.LineMaterial());
        Set(effects, "portalMaterial", EffectAssets.PortalMaterial());
        Set(effects, "sparkMaterial", EffectAssets.SparkMaterial());

        // The body puts itself back together on arrival. Only on a humanoid:
        // the capsule fallback has no material of ours to drive, so the
        // component would sit there writing to nothing.
        //
        // origin is the model root, which MakeMannequin leaves with the feet
        // at its own origin -- that is what the shader's bottom-to-top sweep
        // measures from, and what keeps the pattern on the body instead of
        // anchored to the map.
        if (humanoid)
        {
            BodyDissolve dissolve = root.AddComponent<BodyDissolve>();
            Set(dissolve, "body", visual);
            Set(dissolve, "origin", visual.transform);
            Set(dissolve, "loadout", loadout);
        }

        if (humanoid)
        {
            CharacterAnimator animator = root.AddComponent<CharacterAnimator>();
            Set(animator, "animator", visual.GetComponent<Animator>());
            Set(animator, "model", visual.transform);
            Set(animator, "abilities", loadout);
            Set(animator, "feetY", feetDrop);
            // The clips' own travel speeds, so the stride correction knows
            // how far off the blend positions the body can get. A prefab
            // keeps its own serialised copy of every field, so changing the
            // C# default does nothing to a prefab that already exists --
            // the crouch-speed trap, which is why these are written.
            Set(animator, "walkClipSpeed", CharacterBuilder.WalkSpeed);
            Set(animator, "runClipSpeed", CharacterBuilder.RunSpeed);
            Set(animator, "crouchClipSpeed", CharacterBuilder.CrouchSpeed);
            Set(animator, "crawlClipSpeed", CharacterBuilder.CrawlSpeed);

            // PlaceholderPose is left OFF an imported character on purpose,
            // and this is the one piece of the swap that bites rather than
            // merely not working. It hand-poses the mannequin by writing
            // Euler angles straight onto bones it assumes have identity
            // rotations, which is true of the generated skeleton and of
            // nothing else -- on a Mixamo rig it would fold the body up.
            // So an imported character with an unfilled stance shows Unity's
            // default pose, where the mannequin shows a hand-posed walk. That
            // is the better failure: wrong, and obviously wrong, rather than
            // wrong in a way that looks like a physics bug.
            PlaceholderPose pose = imported ? null : visual.GetComponent<PlaceholderPose>();
            Set(animator, "placeholder", pose);
            if (pose != null)
                Set(pose, "driver", animator);
        }

        EliminationHandler elimination = root.AddComponent<EliminationHandler>();
        MonoBehaviour[] toDisable;

        if (human)
        {
            Camera camera = cameraMount.gameObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 70f;
            cameraMount.gameObject.AddComponent<AudioListener>();
            cameraMount.gameObject.tag = "MainCamera";

            GunArmPlacement arm = root.AddComponent<GunArmPlacement>();
            Set(arm, "gunArm", gunArm);
            Set(arm, "controller", controller);

            // The camera goes out behind the shoulder for a blink and while
            // airborne, and comes back on its own. See ViewPerspective: there
            // is no toggle, because the move is the cue.
            //
            // ownBody is the visual, and it is not optional here despite this
            // body being "visible" already: MakeMannequin's firstPerson flag
            // put every renderer on it into ShadowsOnly, so the local body is
            // a shadow and nothing else. Without this wired, pulling the
            // camera back would show an empty patch of floor with a shadow
            // under it.
            // Step bob, the landing dip and the strafe roll. Added before
            // ViewPerspective, which finds it beside itself and drives it, so
            // that the two cannot disagree about which saw the frame first.
            root.AddComponent<ViewMotion>();

            // The off hand, which is what a cast looks like in first person
            // now that the blink no longer pulls the camera back. Built here
            // rather than beside the gun arm above because the perspective
            // has to be told about it in the same breath -- it owns whether
            // the hand is allowed to draw, and ViewCastHand owns whether it
            // is there at all. ViewCastHand does its own dissolve on it, with
            // the same writer BodyDissolve uses but its own curve -- out and
            // back where a body only ever comes in.
            // The off hand, which comes up on the left of the view while the
            // gun arm above keeps the right. The thumb goes on the viewer's
            // left, which is the silhouette Chris drew; see MakeCastHand,
            // where that is argued out.
            Transform castHand = CharacterBuilder.MakeCastHand(
                pivot, EffectAssets.HandMaterial(), EffectAssets.SkinMaterial(),
                thumbOnPositiveX: true, out Transform[] knuckles);

            ViewCastHand hand = root.AddComponent<ViewCastHand>();
            Set(hand, "loadout", loadout);
            Set(hand, "hand", castHand);
            Set(hand, "view", camera);
            SetArray(hand, "knuckles", knuckles);

            // Resting on the weapon between casts, which is where the
            // original starts from. It also means the first-person view is a
            // hand holding a gun rather than a gun floating on its own.
            Set(hand, "restOnWeapon", true);

            ViewPerspective perspective = root.AddComponent<ViewPerspective>();
            Set(perspective, "cameraPivot", pivot);
            Set(perspective, "cameraMount", cameraMount);
            Set(perspective, "view", camera);
            Set(perspective, "loadout", loadout);
            Set(perspective, "gunArm", gunArm);
            Set(perspective, "castHand", castHand);
            Set(perspective, "ownBody", visual);
            SetMask(perspective, "blockers", 1 << 0);

            PlayerInputReader input = root.AddComponent<PlayerInputReader>();
            Set(input, "stateMachine", machine);
            Set(input, "moveAction", move);
            Set(input, "lookAction", look);
            Set(input, "attackAction", attack);
            Set(input, "crouchAction", crouch);
            Set(input, "walkAction", ActionRef("Walk"));
            Set(input, "walkMultiplier", MoveTuning.WalkMultiplier);
            Set(input, "coverSelectAction", coverSelect);
            Set(input, "jumpAction", jump);
            Set(input, "abilities", loadout);
            SetArray(input, "abilityActions", abilityActions);
            Set(input, "swapWeaponAction", ActionRef("SwapWeapon"));
            Set(input, "weapons", slots);
            Set(input, "look", playerLook);
            // "coverMarkers" is a scene object, wired on the instance.

            toDisable = new MonoBehaviour[] { input, machine, movement };
        }
        else
        {
            BotVision vision = root.AddComponent<BotVision>();
            Set(vision, "eye", pivot);
            SetMask(vision, "sightBlockers", 1 << 0);

            BotHearing hearing = root.AddComponent<BotHearing>();

            BotAim aim = root.AddComponent<BotAim>();
            Set(aim, "vision", vision);
            Set(aim, "look", playerLook);
            Set(aim, "eye", pivot);

            BotFiring firing = root.AddComponent<BotFiring>();
            Set(firing, "vision", vision);
            Set(firing, "aim", aim);
            Set(firing, "stateMachine", machine);

            BotBrain brain = root.AddComponent<BotBrain>();
            Set(brain, "vision", vision);
            Set(brain, "hearing", hearing);
            Set(brain, "aim", aim);
            Set(brain, "eye", pivot);
            Set(brain, "marker", marker);
            Set(brain, "stateMachine", machine);

            BotCover cover = root.AddComponent<BotCover>();
            Set(cover, "self", combatant);

            BotDecision decision = root.AddComponent<BotDecision>();
            Set(decision, "stateMachine", machine);
            Set(decision, "vision", vision);
            Set(decision, "hearing", hearing);
            Set(decision, "cover", cover);
            Set(decision, "self", combatant);

            toDisable = new MonoBehaviour[] { decision, brain, firing, aim, vision, hearing, machine, movement };
        }

        SetArray(elimination, "behavioursToDisable", toDisable);
        SetArray(elimination, "objectsToHide", new Object[] { visual });

        SetLayerRecursive(root, BodyLayer);
        foreach (Hitbox hitbox in hitboxRoot.GetComponentsInChildren<Hitbox>(true))
            hitbox.gameObject.layer = HitboxLayer;

        // Off here, unlike NetworkArena. This arena is where movement and
        // cover get played, and a field of translucent boxes over every bot
        // is noise while doing that. Tick HitboxView on a body in the
        // Hierarchy to see the zones; it takes effect on the next Play and
        // needs no rebuild.
        Set(root.AddComponent<HitboxView>(), "visible", false);

        return SavePrefab(root, name);
    }

    private static void HitboxBox(Transform parent, HitZone zone, Vector3 position, Vector3 size)
    {
        GameObject go = Child(zone.ToString(), parent, position).gameObject;
        go.AddComponent<BoxCollider>().size = size;
        Set(go.AddComponent<Hitbox>(), "zone", (int)zone);
    }

    private static void HitboxSphere(Transform parent, HitZone zone, Vector3 position, float radius)
    {
        GameObject go = Child(zone.ToString(), parent, position).gameObject;
        go.AddComponent<SphereCollider>().radius = radius;
        Set(go.AddComponent<Hitbox>(), "zone", (int)zone);
    }

    // ---------------------------------------------------------------- scene

    private static void BuildScene(
        GameObject playerPrefab, GameObject botPrefab, Paintball ballPrefab, GameObject splatPrefab, Button markerPrefab,
        MatchRules rules, GameCatalogue catalogue, DamageSettings damage,
        Material red, Material blue, Material groundMat, Material bunkerMat)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject sun = new GameObject("Directional Light");
        Light light = sun.AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Field: 30 m wide, 50 m long, red end at -z, blue end at +z.
        GameObject field = new GameObject("Field");
        Primitive(PrimitiveType.Plane, "Ground", field.transform, Vector3.zero, new Vector3(3f, 1f, 5f), groundMat, keepCollider: true);
        // The boundary walls are 4 m, not the 2 m they were. Jumping from the
        // top of a 2.4 m tower puts the feet at 3.6 m, which cleared a 2 m
        // wall, and there is no kill floor to recover anyone who leaves: they
        // fall for ever. Four metres is out of reach of anything that can be
        // stood on in here.
        // The west wall opens the same way the east one does, onto the range
        // room. Mirrored rather than a doorway so one NavMesh still spans both
        // and the opening cannot be the thing that makes the range unreachable.
        Wall(field.transform, new Vector3(-15.5f, 2f, -16.7f), new Vector3(1f, 4f, 16.6f), bunkerMat);
        Wall(field.transform, new Vector3(-15.5f, 2f, 16.7f), new Vector3(1f, 4f, 16.6f), bunkerMat);
        Wall(field.transform, new Vector3(0f, 2f, -25.5f), new Vector3(32f, 4f, 1f), bunkerMat);
        Wall(field.transform, new Vector3(0f, 2f, 25.5f), new Vector3(32f, 4f, 1f), bunkerMat);

        // The east wall opens for the whole frontage of the building next
        // door, and the ground carries on as an apron in front of it. Not a
        // narrow doorway: the roof has no parapet on this side, so what is
        // below that edge has to be floor the whole way along, or a drop off
        // the roof lands in a hole instead of on the ground. One NavMesh
        // spans the lot, which is what makes cover upstairs reachable.
        Wall(field.transform, new Vector3(15.5f, 2f, -16.7f), new Vector3(1f, 4f, 16.6f), bunkerMat);
        Wall(field.transform, new Vector3(15.5f, 2f, 16.7f), new Vector3(1f, 4f, 16.6f), bunkerMat);
        Box(field.transform, "Apron", new Vector3(16.8f, -0.15f, 0f), new Vector3(3.6f, 0.3f, 16.8f), groundMat);
        Wall(field.transform, new Vector3(17.2f, 2f, -8.6f), new Vector3(4.4f, 4f, 0.4f), bunkerMat);
        Wall(field.transform, new Vector3(17.2f, 2f, 8.6f), new Vector3(4.4f, 4f, 0.4f), bunkerMat);

        Transform redEnd = Child("Red End", field.transform, new Vector3(0f, 0f, -22f));
        Transform blueEnd = Child("Blue End", field.transform, new Vector3(0f, 0f, 22f));
        FieldLayout layout = field.AddComponent<FieldLayout>();
        Set(layout, "redEnd", redEnd);
        Set(layout, "blueEnd", blueEnd);
        Set(layout, "halfWidth", 14f);

        // Mirrored cover. Crouch bunkers are 1.2 m tall: a crouched head is
        // hidden, a standing one is not. The two tall ones are stand-up cover.
        Transform cover = Child("Cover", field.transform, Vector3.zero);
        float[] rows = { 6f, 13f };
        float[] columns = { -8f, 0f, 8f };
        int n = 0;
        foreach (float z in rows)
            foreach (float x in columns)
            {
                Bunker(cover, $"Bunker {++n}", new Vector3(x, 0f, -z), 3f, 1.2f, Stance.Crouched, bunkerMat);
                Bunker(cover, $"Bunker {++n}", new Vector3(x, 0f, z), 3f, 1.2f, Stance.Crouched, bunkerMat);
            }
        Bunker(cover, $"Bunker {++n}", new Vector3(-4f, 0f, 0f), 2f, 1.2f, Stance.Crouched, bunkerMat);
        Bunker(cover, $"Bunker {++n}", new Vector3(4f, 0f, 0f), 2f, 1.2f, Stance.Crouched, bunkerMat);
        Bunker(cover, $"Tower {++n}", new Vector3(-11f, 0f, -2.5f), 1.5f, 2.4f, Stance.Standing, bunkerMat);
        Bunker(cover, $"Tower {++n}", new Vector3(11f, 0f, 2.5f), 1.5f, 2.4f, Stance.Standing, bunkerMat);

        Building(field.transform, new Vector3(26f, 0f, 0f), bunkerMat, groundMat);

        // West, mirroring the building to the east. A child of Field for the
        // same reason: that NavMeshSurface collects its children, so one bake
        // covers the field, the corridor and the range hall.
        RangeRoom(field.transform, bunkerMat, groundMat, damage);

        NavMeshSurface surface = field.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.layerMask = 1 << 0;

        // Spawns: three per team on the back line.
        Transform spawns = new GameObject("Spawn Points").transform;
        Spawn(spawns, TeamId.Red, new Vector3(-6f, 1.1f, -21f), BotRole.Laner, Lane.Left);
        Spawn(spawns, TeamId.Red, new Vector3(0f, 1.1f, -21f), BotRole.BackAnchor, Lane.Centre);
        Spawn(spawns, TeamId.Red, new Vector3(6f, 1.1f, -21f), BotRole.SnakeRunner, Lane.Right);
        Spawn(spawns, TeamId.Blue, new Vector3(6f, 1.1f, 21f), BotRole.Laner, Lane.Left);
        Spawn(spawns, TeamId.Blue, new Vector3(0f, 1.1f, 21f), BotRole.BackAnchor, Lane.Centre);
        Spawn(spawns, TeamId.Blue, new Vector3(-6f, 1.1f, 21f), BotRole.SnakeRunner, Lane.Right);

        // Match systems.
        GameObject game = new GameObject("Game");
        game.AddComponent<PerformanceSettings>();
        MatchManager match = game.AddComponent<MatchManager>();
        Set(match, "rules", rules);
        RoundManager rounds = game.AddComponent<RoundManager>();
        Set(rounds, "match", match);
        Spawner spawner = game.AddComponent<Spawner>();
        game.AddComponent<MatchOverScreen>();

        // The arena is walled high enough that jumping cannot leave it, but
        // that only holds until an ability moves a player vertically. This is
        // the thing that actually catches it.
        OutOfBounds bounds = game.AddComponent<OutOfBounds>();
        Set(bounds, "spawner", spawner);

        PaintballPool pool = new GameObject("Paintball Pool").AddComponent<PaintballPool>();
        Set(pool, "prefab", ballPrefab);
        SplatManager splats = new GameObject("Splats").AddComponent<SplatManager>();
        Set(splats, "splatPrefab", splatPrefab);

        // Explicit for the same reason hitLayers is: the committed scene
        // holds the old 0.3-0.6, and a serialised value wins over a field
        // initialiser.
        Set(splats, "sizeRange", new Vector2(0.1f, 0.16f));

        GameObject debug = new GameObject("Debug");
        DebugHud hud = debug.AddComponent<DebugHud>();
        DebugMenu menu = debug.AddComponent<DebugMenu>();
        Set(menu, "hud", hud);
        debug.AddComponent<LogFile>();
        debug.AddComponent<EliminationLogger>();
        debug.AddComponent<MatchLogger>();

        GameObject events = new GameObject("EventSystem");
        events.AddComponent<EventSystem>();
        events.AddComponent<InputSystemUIInputModule>();

        // Bodies: the human plus two bots on red, three bots on blue.
        //
        // Every bot goes under one parent so the lot can be switched off with
        // a single tick, which is the point: an inactive GameObject never runs
        // Awake, so those Combatants never register, the roster comes back
        // with one team on it, and RoundManager drops into free roam. No
        // rebuild needed to change your mind either way.
        GameObject player = Body(playerPrefab, "Player", TeamId.Red, new Vector3(0f, 1.1f, -21f), red, pool, null);

        GameObject bots = new GameObject("Bots");
        Body(botPrefab, "Red Bot 1", TeamId.Red, new Vector3(-6f, 1.1f, -21f), red, pool, bots.transform);
        Body(botPrefab, "Red Bot 2", TeamId.Red, new Vector3(6f, 1.1f, -21f), red, pool, bots.transform);
        Body(botPrefab, "Blue Bot 1", TeamId.Blue, new Vector3(6f, 1.1f, 21f), blue, pool, bots.transform);
        Body(botPrefab, "Blue Bot 2", TeamId.Blue, new Vector3(0f, 1.1f, 21f), blue, pool, bots.transform);
        Body(botPrefab, "Blue Bot 3", TeamId.Blue, new Vector3(-6f, 1.1f, 21f), blue, pool, bots.transform);
        bots.SetActive(SpawnBots);

        Debug.Log(SpawnBots
            ? "TestArenaBuilder: bots ON. Tools > UnityPB > Spawn Bots to turn them off."
            : "TestArenaBuilder: bots OFF, so the round runs as free roam. "
              + "Tools > UnityPB > Spawn Bots, or tick the Bots object in the Hierarchy.");

        // Cover markers: tap one to run to that cover.
        GameObject canvasGo = new GameObject("HUD Canvas", typeof(RectTransform));
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        RectTransform markerParent = new GameObject("Cover Markers", typeof(RectTransform)).GetComponent<RectTransform>();
        markerParent.SetParent(canvasGo.transform, false);
        markerParent.anchorMin = Vector2.zero;
        markerParent.anchorMax = Vector2.one;
        markerParent.offsetMin = Vector2.zero;
        markerParent.offsetMax = Vector2.zero;
        CoverMarkerDisplay markers = canvasGo.AddComponent<CoverMarkerDisplay>();
        Set(markers, "viewCamera", player.GetComponentInChildren<Camera>());
        Set(markers, "player", player.transform);
        Set(markers, "markerPrefab", markerPrefab);
        Set(markers, "markerParent", markerParent);
        Set(markers, "playerCombatant", player.GetComponent<Combatant>());
        SetMask(markers, "sightBlockers", 1 << 0);
        Set(player.GetComponent<PlayerInputReader>(), "coverMarkers", markers);

        // Touch look. TouchLookArea came across from the paintball project but
        // nothing ever instantiated it, so there was no way to look around on
        // mobile at all. A full-screen transparent Image is the drag surface;
        // it goes first in the hierarchy so cover marker taps still win the
        // raycast, since UI picking favours the later sibling. Right half only,
        // so it does not fight the movement stick on the left.
        GameObject lookAreaGo = new GameObject("Touch Look Area", typeof(RectTransform));
        RectTransform lookArea = lookAreaGo.GetComponent<RectTransform>();
        lookArea.SetParent(canvasGo.transform, false);
        lookArea.anchorMin = new Vector2(0.5f, 0f);
        lookArea.anchorMax = Vector2.one;
        lookArea.offsetMin = Vector2.zero;
        lookArea.offsetMax = Vector2.zero;
        lookArea.SetAsFirstSibling();
        Image lookSurface = lookAreaGo.AddComponent<Image>();
        lookSurface.color = new Color(0f, 0f, 0f, 0f);
        lookSurface.raycastTarget = true;
        // Wired to the reader, not to PlayerLook. The widget used to hold a
        // PlayerLook and call AddLook from its own drag handler, which made it
        // useless on a networked body -- NetPlayer aims through the KCC and the
        // look has to be summed into the tick's input. It reports a delta now
        // and whoever reads the rest of the frame's input takes it.
        TouchLookArea touchLook = lookAreaGo.AddComponent<TouchLookArea>();
        Set(player.GetComponent<PlayerInputReader>(), "touchLook", touchLook);

        // Touch movement: a left-half stick to match the look area on the
        // right, the usual phone shooter layout. Swap the two anchorMin /
        // anchorMax pairs to hand it over. The handle is only visible while a
        // finger is down, and the stick plants itself wherever that finger
        // lands rather than sitting in one corner.
        GameObject stickGo = new GameObject("Touch Move Stick", typeof(RectTransform));
        RectTransform stickArea = stickGo.GetComponent<RectTransform>();
        stickArea.SetParent(canvasGo.transform, false);
        stickArea.anchorMin = Vector2.zero;
        stickArea.anchorMax = new Vector2(0.5f, 1f);
        stickArea.offsetMin = Vector2.zero;
        stickArea.offsetMax = Vector2.zero;
        stickArea.pivot = new Vector2(0.5f, 0.5f);
        stickArea.SetAsFirstSibling();
        Image stickSurface = stickGo.AddComponent<Image>();
        stickSurface.color = new Color(0f, 0f, 0f, 0f);
        stickSurface.raycastTarget = true;

        RectTransform handle = new GameObject("Handle", typeof(RectTransform)).GetComponent<RectTransform>();
        handle.SetParent(stickArea, false);
        handle.anchorMin = new Vector2(0.5f, 0.5f);
        handle.anchorMax = new Vector2(0.5f, 0.5f);
        handle.pivot = new Vector2(0.5f, 0.5f);
        handle.sizeDelta = new Vector2(80f, 80f);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(1f, 1f, 1f, 0.35f);
        handleImage.raycastTarget = false;
        handle.gameObject.SetActive(false);

        TouchMoveStick stick = stickGo.AddComponent<TouchMoveStick>();
        Set(stick, "handle", handle);
        Set(player.GetComponent<PlayerInputReader>(), "touchMove", stick);

        // Fire button. Attack binds only to <Mouse>/leftButton and the pad
        // trigger, and a touchscreen is neither, so there was no way to shoot
        // on mobile at all. Binding Attack to primaryTouch instead would fire
        // on every look drag, hence a button.
        //
        // Parented last, so it sits above the look area and above the cover
        // markers: a marker drifting into the corner must not steal the
        // trigger.
        RectTransform fireRect = new GameObject("Fire Button", typeof(RectTransform)).GetComponent<RectTransform>();
        fireRect.SetParent(canvasGo.transform, false);
        fireRect.anchorMin = new Vector2(1f, 0f);
        fireRect.anchorMax = new Vector2(1f, 0f);
        fireRect.pivot = new Vector2(1f, 0f);
        fireRect.sizeDelta = TouchLayout.FireSize;
        fireRect.anchoredPosition = TouchLayout.FireOffset;
        Image fireImage = fireRect.gameObject.AddComponent<Image>();
        fireImage.color = TouchLayout.Idle;
        fireImage.raycastTarget = true;
        TouchHoldButton fireButton = fireRect.gameObject.AddComponent<TouchHoldButton>();
        Set(fireButton, "tint", fireImage);
        Set(player.GetComponent<PlayerInputReader>(), "touchFire", fireButton);

        // Crouch, on the left as asked. Anchored to the left edge at mid
        // height rather than in the bottom corner: the stick plants itself
        // wherever the thumb lands anywhere in the left half, so a button in
        // the thumb's resting zone would keep stealing stick presses.
        // Parented after the stick, so where they do overlap the button wins.
        RectTransform crouchRect = new GameObject("Crouch Button", typeof(RectTransform)).GetComponent<RectTransform>();
        crouchRect.SetParent(canvasGo.transform, false);
        crouchRect.anchorMin = new Vector2(0f, 0.5f);
        crouchRect.anchorMax = new Vector2(0f, 0.5f);
        crouchRect.pivot = new Vector2(0f, 0.5f);
        crouchRect.sizeDelta = TouchLayout.CrouchSize;
        crouchRect.anchoredPosition = TouchLayout.CrouchOffset;
        Image crouchImage = crouchRect.gameObject.AddComponent<Image>();
        crouchImage.color = TouchLayout.Idle;
        crouchImage.raycastTarget = true;
        TouchHoldButton crouchButton = crouchRect.gameObject.AddComponent<TouchHoldButton>();
        Set(crouchButton, "tint", crouchImage);
        Set(player.GetComponent<PlayerInputReader>(), "touchCrouch", crouchButton);

        // Jump, stacked above fire rather than mirrored opposite crouch: both
        // of these are fired in the middle of a gunfight, so both belong under
        // the right thumb. Smaller than fire, because fire is the one you hunt
        // for without looking.
        RectTransform jumpRect = new GameObject("Jump Button", typeof(RectTransform)).GetComponent<RectTransform>();
        jumpRect.SetParent(canvasGo.transform, false);
        jumpRect.anchorMin = new Vector2(1f, 0f);
        jumpRect.anchorMax = new Vector2(1f, 0f);
        jumpRect.pivot = new Vector2(1f, 0f);
        jumpRect.sizeDelta = TouchLayout.JumpSize;
        jumpRect.anchoredPosition = TouchLayout.JumpOffset;
        Image jumpImage = jumpRect.gameObject.AddComponent<Image>();
        jumpImage.color = TouchLayout.Idle;
        jumpImage.raycastTarget = true;
        TouchHoldButton jumpButton = jumpRect.gameObject.AddComponent<TouchHoldButton>();
        Set(jumpButton, "tint", jumpImage);

        // The touch gate for the variable jump height. A tap on a screen
        // button is short by nature, so without this every jump on a phone
        // would be a cut one and the full 1.29 m would be unreachable. It is
        // the only button that sets it.
        Set(jumpButton, "minimumHold", MoveTuning.TouchJumpHold);
        Set(player.GetComponent<PlayerInputReader>(), "touchJump", jumpButton);

        // The pool, top-left, as a column of pips rather than a bar. Both
        // reference documents point the same way: the source draws the pool as
        // a stack of circles and the buy menu prices every ability in those
        // same circles, so "this costs two of those" is readable without a
        // number. The leading pip fills fractionally, which was the one thing
        // a bar did better.
        //
        // Top-left rather than the source's bottom-left, per the mobile clash
        // note in hud-reference.md: bottom-left is the stick and crouch.
        RectTransform essenceRect = new GameObject("Essence Meter", typeof(RectTransform)).GetComponent<RectTransform>();
        essenceRect.SetParent(canvasGo.transform, false);
        essenceRect.anchorMin = new Vector2(0f, 1f);
        essenceRect.anchorMax = new Vector2(0f, 1f);
        essenceRect.pivot = new Vector2(0f, 1f);
        essenceRect.sizeDelta = new Vector2(26f, 270f);
        essenceRect.anchoredPosition = new Vector2(44f, -44f);

        // Ten pips against a 100 pool, so one pip is ten essence: Teleport
        // costs two and Wired Reflexes locks two and a half. Serialised on the
        // meter, not here, so the count can follow the type's capacity later.
        const int PipCount = 10;
        Image[] essencePips = new Image[PipCount];
        for (int i = 0; i < PipCount; i++)
        {
            RectTransform pip = new GameObject($"Pip {i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
            pip.SetParent(essenceRect, false);

            // Anchored by fraction of the column, so the meter keeps its
            // proportions at any size or aspect. Index 0 is the bottom, which
            // is the order EssenceMeter fills them in.
            float low = i / (float)PipCount;
            float high = (i + 1) / (float)PipCount;
            pip.anchorMin = new Vector2(0f, low);
            pip.anchorMax = new Vector2(1f, high);
            pip.offsetMin = new Vector2(0f, 3f);
            pip.offsetMax = new Vector2(0f, -3f);

            Image pipImage = pip.gameObject.AddComponent<Image>();
            pipImage.raycastTarget = false;
            essencePips[i] = pipImage;
        }

        EssenceMeter essenceMeter = essenceRect.gameObject.AddComponent<EssenceMeter>();
        Set(essenceMeter, "essence", player.GetComponent<Essence>());
        SetArray(essenceMeter, "pips", essencePips);

        // Ability slots: a column up the right edge above jump. On touch the
        // tile *is* the button, which is why these are deliberately not in
        // the TouchControls list below — see AbilitySlotTile. They stay
        // visible on desktop as a readout and stop raycasting instead.
        //
        // Parented after the look area and the other buttons so they sit
        // above both: nothing underneath may steal a tap aimed at a tile.
        //
        // The shape follows the source's slot tiles: a square face with a
        // bracket down one side and the key it answers to beside it. The
        // brackets are ours and plain, because the distinctive thing about
        // the original panels is exactly the part that must not be copied.

        // The HUD can draw words now. TMP's essential resources live under
        // Assets/TextMesh Pro and are committed, so this is found without
        // anyone running the import menu item first. Non-fatal if it is
        // missing: Label leaves the font unset and TMP falls back to the one
        // in its settings, which costs the look and not the scene.
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
        {
            Debug.LogWarning(
                "Test arena: LiberationSans SDF not found, so the HUD labels fall back to TextMesh Pro's default font. " +
                "Window > TextMeshPro > Import TMP Essential Resources puts it back.");
        }

        AbilityLoadout playerAbilities = player.GetComponent<AbilityLoadout>();
        AbilitySlotTile[] abilityTiles = new AbilitySlotTile[4];
        for (int i = 0; i < abilityTiles.Length; i++)
        {
            RectTransform slotRect = new GameObject($"Ability Slot {i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
            slotRect.SetParent(canvasGo.transform, false);
            slotRect.anchorMin = new Vector2(1f, 0f);
            slotRect.anchorMax = new Vector2(1f, 0f);
            slotRect.pivot = new Vector2(1f, 0f);
            slotRect.sizeDelta = TouchLayout.AbilityTileSize;
            slotRect.anchoredPosition = TouchLayout.AbilityTileOffset(i);

            Image slotImage = slotRect.gameObject.AddComponent<Image>();

            // The bracket, outside the face on the left so it does not eat
            // into the tap target. Tinted with the tile by AbilitySlotTile.
            RectTransform frameRect = new GameObject("Bracket", typeof(RectTransform)).GetComponent<RectTransform>();
            frameRect.SetParent(slotRect, false);
            frameRect.anchorMin = new Vector2(0f, 0f);
            frameRect.anchorMax = new Vector2(0f, 1f);
            frameRect.pivot = new Vector2(1f, 0.5f);
            frameRect.sizeDelta = new Vector2(7f, 0f);
            frameRect.anchoredPosition = new Vector2(-6f, 0f);
            Image frameImage = frameRect.gameObject.AddComponent<Image>();
            frameImage.raycastTarget = false;

            // Which key this slot answers to, as a digit in the corner. It
            // was a row of marks until TextMesh Pro's font assets were
            // imported, and a 3 is simply clearer than three dots.
            // AbilitySlotTile hides it on touch, where there is no key.
            TextMeshProUGUI keyText = Label(slotRect, "Key", font, 15f, TextAlignmentOptions.TopLeft);
            RectTransform keyRect = keyText.rectTransform;
            keyRect.anchorMin = new Vector2(0f, 1f);
            keyRect.anchorMax = new Vector2(0f, 1f);
            keyRect.pivot = new Vector2(0f, 1f);
            keyRect.sizeDelta = new Vector2(22f, 22f);
            keyRect.anchoredPosition = new Vector2(6f, -4f);
            keyText.color = new Color(1f, 1f, 1f, 0.55f);
            keyText.SetText((i + 1).ToString());

            // The ability's name, out to the left of the tile and
            // right-aligned, so every name ends at the same place however
            // long it is. Outside the face rather than on it, because a
            // label on the tile would have to shrink to fit the longest
            // name and the tile is also the tap target on touch.
            TextMeshProUGUI nameText = Label(slotRect, "Name", font, 19f, TextAlignmentOptions.MidlineRight);
            RectTransform nameRect = nameText.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0.5f);
            nameRect.anchorMax = new Vector2(0f, 0.5f);
            nameRect.pivot = new Vector2(1f, 0.5f);
            nameRect.sizeDelta = new Vector2(260f, 30f);
            nameRect.anchoredPosition = new Vector2(-18f, 0f);

            // Two price rows along the bottom of the face: what it costs to
            // use, and what it holds. See AbilitySlotTile.
            Image[] costPips = PipRow(slotRect, "Cost", 14f, 4);
            Image[] reservePips = PipRow(slotRect, "Reserve", 25f, 4);

            // A smaller square in the middle, on only while a sustained
            // ability is running. Never a raycast target: it sits over the
            // tile and would otherwise eat the tap meant for it.
            RectTransform markRect = new GameObject("Running", typeof(RectTransform)).GetComponent<RectTransform>();
            markRect.SetParent(slotRect, false);
            markRect.anchorMin = new Vector2(0.5f, 0.5f);
            markRect.anchorMax = new Vector2(0.5f, 0.5f);
            markRect.pivot = new Vector2(0.5f, 0.5f);
            markRect.sizeDelta = new Vector2(24f, 24f);
            markRect.anchoredPosition = new Vector2(0f, 6f);
            Image markImage = markRect.gameObject.AddComponent<Image>();
            markImage.color = new Color(1f, 0.95f, 0.85f, 0.95f);
            markImage.raycastTarget = false;

            AbilitySlotTile tile = slotRect.gameObject.AddComponent<AbilitySlotTile>();
            Set(tile, "loadout", playerAbilities);
            Set(tile, "slotIndex", i);
            Set(tile, "tile", slotImage);
            Set(tile, "frame", frameImage);
            Set(tile, "runningMark", markImage);
            Set(tile, "meter", essenceMeter);
            SetArray(tile, "costPips", costPips);
            SetArray(tile, "reservePips", reservePips);
            Set(tile, "keyLabel", keyText);
            Set(tile, "nameLabel", nameText);
            abilityTiles[i] = tile;
        }

        // One switch for the whole on-screen overlay. On desktop these are
        // drawn over the game and, worse, eat mouse clicks, which is what
        // stopped the cover markers working there. Listed rather than
        // reparented under a single object, because the canvas child order
        // above is load-bearing: see TouchControls.
        TouchControls touchControls = canvasGo.AddComponent<TouchControls>();
        SetArray(touchControls, "controls", new Object[]
        {
            stickGo, lookAreaGo, fireRect.gameObject, crouchRect.gameObject, jumpRect.gameObject,
        });
        Set(player.GetComponent<PlayerInputReader>(), "touchControls", touchControls);

        // Wired after the overlay exists, because each tile asks it whether
        // this device takes taps at all.
        for (int i = 0; i < abilityTiles.Length; i++)
            Set(abilityTiles[i], "touchControls", touchControls);

        // The round clock, top-centre. The source puts it bottom-right beside
        // the health bar, which on touch is exactly where fire and jump are —
        // the mobile clash hud-reference.md warns about. Top-centre is clear
        // on both devices, and it is where the genre usually puts a round
        // timer anyway, so nothing is lost by moving it.
        //
        // RoundTimer hides it in free roam, so testing alone shows no clock.
        TextMeshProUGUI clockText = Label(
            (RectTransform)canvasGo.transform, "Round Timer", font, 34f, TextAlignmentOptions.Top);
        RectTransform clockRect = clockText.rectTransform;
        clockRect.anchorMin = new Vector2(0.5f, 1f);
        clockRect.anchorMax = new Vector2(0.5f, 1f);
        clockRect.pivot = new Vector2(0.5f, 1f);
        clockRect.sizeDelta = new Vector2(180f, 46f);
        clockRect.anchoredPosition = new Vector2(0f, -24f);

        RoundTimer roundTimer = clockRect.gameObject.AddComponent<RoundTimer>();
        Set(roundTimer, "round", rounds);
        Set(roundTimer, "label", clockText);

        // The health bar, bottom-centre. Health is 100 points now, and until
        // this existed there was nothing on screen that said so: the only
        // feedback for damage was dying.
        //
        // Not bottom-right beside the weapon, where the source puts it and
        // where hud-reference.md element 9 says it belongs, because on touch
        // bottom-right is fire and jump — the same clash that moved essence
        // and the round clock. Bottom-centre is empty on both devices, so one
        // layout serves both.
        RectTransform healthRect = new GameObject("Health Bar", typeof(RectTransform)).GetComponent<RectTransform>();
        healthRect.SetParent(canvasGo.transform, false);
        healthRect.anchorMin = new Vector2(0.5f, 0f);
        healthRect.anchorMax = new Vector2(0.5f, 0f);
        healthRect.pivot = new Vector2(0.5f, 0f);
        healthRect.sizeDelta = new Vector2(360f, 18f);
        healthRect.anchoredPosition = new Vector2(0f, 44f);

        // The track: what is left of you is drawn over this, so the track
        // showing through *is* the damage taken. One image rather than a
        // second driven fill.
        Image healthTrack = healthRect.gameObject.AddComponent<Image>();
        healthTrack.color = new Color(0.5f, 0.12f, 0.12f, 0.45f);
        healthTrack.raycastTarget = false;

        RectTransform healthFill = new GameObject("Fill", typeof(RectTransform)).GetComponent<RectTransform>();
        healthFill.SetParent(healthRect, false);
        healthFill.anchorMin = Vector2.zero;
        healthFill.anchorMax = Vector2.one;
        healthFill.offsetMin = Vector2.zero;
        healthFill.offsetMax = Vector2.zero;
        Image healthFillImage = healthFill.gameObject.AddComponent<Image>();
        healthFillImage.raycastTarget = false;

        // Quarter marks, over the fill so they stay readable at any health.
        // Three of them, at 25 / 50 / 75: they turn "about half" into "two
        // more of those", which is what a bar cannot say on its own. Parented
        // after the fill because uGUI draws later siblings on top.
        for (int i = 1; i < 4; i++)
        {
            RectTransform tick = new GameObject($"Tick {i}", typeof(RectTransform)).GetComponent<RectTransform>();
            tick.SetParent(healthRect, false);
            tick.anchorMin = new Vector2(i / 4f, 0f);
            tick.anchorMax = new Vector2(i / 4f, 1f);
            tick.pivot = new Vector2(0.5f, 0.5f);
            tick.sizeDelta = new Vector2(2f, -6f);
            tick.anchoredPosition = Vector2.zero;
            Image tickImage = tick.gameObject.AddComponent<Image>();
            tickImage.color = new Color(0f, 0f, 0f, 0.35f);
            tickImage.raycastTarget = false;
        }

        // The number, to the right of the bar rather than on it: a label over
        // a bar that changes colour under it is the one place this HUD would
        // have had to fight itself for contrast.
        TextMeshProUGUI healthText = Label(healthRect, "Points", font, 22f, TextAlignmentOptions.MidlineLeft);
        RectTransform healthTextRect = healthText.rectTransform;
        healthTextRect.anchorMin = new Vector2(1f, 0.5f);
        healthTextRect.anchorMax = new Vector2(1f, 0.5f);
        healthTextRect.pivot = new Vector2(0f, 0.5f);
        healthTextRect.sizeDelta = new Vector2(70f, 28f);
        healthTextRect.anchoredPosition = new Vector2(12f, 0f);

        HealthBar healthBar = healthRect.gameObject.AddComponent<HealthBar>();
        Set(healthBar, "health", player.GetComponent<Health>());
        Set(healthBar, "fill", healthFill);
        Set(healthBar, "fillImage", healthFillImage);
        Set(healthBar, "label", healthText);


        // What you are holding, directly above the health bar.
        //
        // NOT bottom-right, where the source puts the weapon and where
        // hud-reference.md element 9 says it belongs. That corner is the one
        // place on a phone that is completely spoken for -- fire owns the
        // bottom 252 px of it, jump sits from 272 to 402, and the four
        // ability tiles are stacked above that. It is the same clash that
        // moved essence to the top-left, the round clock to the top-centre
        // and the health bar here, and it has the same answer: bottom-centre
        // is empty on both devices, so one layout serves both.
        //
        // Above the bar rather than beside it, so the two of them read as one
        // block of \"what I am\" rather than as two things that happen to be
        // near each other.
        //
        // On touch the tile IS the swap button, because there is no X key on a
        // phone. On desktop the cursor is captured while you play so nothing
        // here can be clicked, and the key label is the control. Same two
        // captions, one rect -- the arrangement the lobby chip and the ability
        // tiles both already use.
        RectTransform weaponRect = new GameObject("Weapon Tile", typeof(RectTransform)).GetComponent<RectTransform>();
        weaponRect.SetParent(canvasGo.transform, false);
        weaponRect.anchorMin = new Vector2(0.5f, 0f);
        weaponRect.anchorMax = new Vector2(0.5f, 0f);
        weaponRect.pivot = new Vector2(0.5f, 0f);
        weaponRect.sizeDelta = new Vector2(220f, 40f);
        weaponRect.anchoredPosition = new Vector2(0f, 72f);

        Image weaponPanel = weaponRect.gameObject.AddComponent<Image>();
        weaponPanel.color = new Color(1f, 0.72f, 0.26f, 0.5f);

        TextMeshProUGUI weaponName = Label(weaponRect, "Name", font, 20f, TextAlignmentOptions.MidlineLeft);
        RectTransform weaponNameRect = weaponName.rectTransform;
        weaponNameRect.anchorMin = new Vector2(0f, 0f);
        weaponNameRect.anchorMax = new Vector2(1f, 1f);
        weaponNameRect.offsetMin = new Vector2(12f, 0f);
        weaponNameRect.offsetMax = new Vector2(-40f, 0f);

        TextMeshProUGUI weaponKey = Label(weaponRect, "Key", font, 16f, TextAlignmentOptions.MidlineRight);
        RectTransform weaponKeyRect = weaponKey.rectTransform;
        weaponKeyRect.anchorMin = new Vector2(1f, 0f);
        weaponKeyRect.anchorMax = new Vector2(1f, 1f);
        weaponKeyRect.pivot = new Vector2(1f, 0.5f);
        weaponKeyRect.sizeDelta = new Vector2(34f, 0f);
        weaponKeyRect.anchoredPosition = new Vector2(-10f, 0f);
        weaponKey.SetText("X");

        // One mark per carried weapon, along the top edge. How many you have
        // is worth saying when only one of their names is ever on screen.
        var weaponMarks = new Object[2];
        for (int i = 0; i < weaponMarks.Length; i++)
        {
            RectTransform mark = new GameObject($"Slot {i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
            mark.SetParent(weaponRect, false);
            mark.anchorMin = new Vector2(0f, 1f);
            mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0f, 1f);
            mark.sizeDelta = new Vector2(22f, 3f);
            mark.anchoredPosition = new Vector2(12f + i * 26f, -5f);
            Image markImage = mark.gameObject.AddComponent<Image>();
            markImage.raycastTarget = false;
            weaponMarks[i] = markImage;
        }

        WeaponTile weaponTile = weaponRect.gameObject.AddComponent<WeaponTile>();
        Set(weaponTile, "slots", player.GetComponent<WeaponSlots>());
        Set(weaponTile, "tile", weaponPanel);
        Set(weaponTile, "nameLabel", weaponName);
        Set(weaponTile, "keyLabel", weaponKey);
        SetArray(weaponTile, "slotMarks", weaponMarks);
        Set(weaponTile, "touchControls", touchControls);

        // Deliberately NOT added to TouchControls' list, which is the same
        // exception the ability tiles take: everything in that list is
        // deactivated outright on a desktop, and this has to stay legible
        // there. Only its raycasting follows the input model, which the
        // component decides for itself.

        // A centre dot. Nothing ever drew one, which was survivable while the
        // only thing aim did was shoot, but picking cover by aim needs the
        // player to see where the centre of the screen is. Added last so it
        // draws over everything, and never a raycast target, because it sits
        // exactly where a touch would land.
        RectTransform crosshair = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
        crosshair.SetParent(canvasGo.transform, false);
        crosshair.anchorMin = new Vector2(0.5f, 0.5f);
        crosshair.anchorMax = new Vector2(0.5f, 0.5f);
        crosshair.pivot = new Vector2(0.5f, 0.5f);
        crosshair.anchoredPosition = Vector2.zero;
        crosshair.sizeDelta = new Vector2(6f, 6f);
        Image crosshairImage = crosshair.gameObject.AddComponent<Image>();
        crosshairImage.color = new Color(1f, 1f, 1f, 0.75f);
        crosshairImage.raycastTarget = false;

        // The catalogue, last of all, so its backdrop covers the whole HUD
        // including the crosshair — which is right: while you are reading the
        // menu you are not aiming.
        //
        // One empty object and five references. BuyMenu lays itself out, for
        // the reason given in its own comment: the number of rows is a fact
        // about the catalogue, not about this scene.
        RectTransform menuRect = new GameObject("Catalogue Menu", typeof(RectTransform)).GetComponent<RectTransform>();
        menuRect.SetParent(canvasGo.transform, false);
        menuRect.anchorMin = Vector2.zero;
        menuRect.anchorMax = Vector2.one;
        menuRect.offsetMin = Vector2.zero;
        menuRect.offsetMax = Vector2.zero;

        BuyMenu buyMenu = menuRect.gameObject.AddComponent<BuyMenu>();
        Set(buyMenu, "catalogue", catalogue);
        Set(buyMenu, "font", font);
        Set(buyMenu, "player", player.GetComponent<PlayerInputReader>());
        Set(buyMenu, "touchControls", touchControls);
        Set(buyMenu, "meter", essenceMeter);

        InputActionReference catalogueAction = ActionRef("Catalogue");
        if (catalogueAction != null)
        {
            Set(buyMenu, "toggleAction", catalogueAction);
        }
        else
        {
            Debug.LogWarning(
                "Test arena: no Catalogue action in PlayerControls, so Tab will not open the menu. "
                + "On touch the GEAR button still will.");
        }

        // The way out, on its own object and its own canvas above everything
        // else. Until this existed TestArena had no exit at all -- not to the
        // menu, not out of the process -- so a build that started here could
        // only be closed with alt+F4, which is the same trap NetworkArena was
        // in before the lobby grew an Escape handler.
        //
        // Like BuyMenu, it lays itself out and only wants its references.
        var pauseObject = new GameObject("Pause Menu");
        PauseMenu pauseMenu = pauseObject.AddComponent<PauseMenu>();
        Set(pauseMenu, "player", player.GetComponent<PlayerInputReader>());
        Set(pauseMenu, "touchControls", touchControls);
        Set(pauseMenu, "font", font);

        // Bake after everything is placed; only the field's own children count.
        surface.BuildNavMesh();
        string navPath = $"{Root}/Scenes/TestArena_NavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
        EditorUtility.SetDirty(surface);

        EditorSceneManager.SaveScene(scene, ScenePath);

        // Add ourselves to the build without disturbing what is already
        // there. This used to assign over the whole list, which silently
        // dropped NetworkArena. Appending rather than leading is the other
        // half of that: the front belongs to Menu.unity, which is the scene
        // a build boots into and where offline or online is chosen.
        if (EditorBuildSettings.scenes.All(s => s.path != ScenePath))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Append(new EditorBuildSettingsScene(ScenePath, true))
                .ToArray();

        // And make sure the menu is still in front of us, in case this is the
        // rebuild that follows an older project's saved order.
        MenuBuilder.AddSceneToBuild();
    }

    private static GameObject Body(GameObject prefab, string name, TeamId team, Vector3 position, Material colour, PaintballPool pool, Transform parent)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(team == TeamId.Red ? Vector3.forward : Vector3.back);
        Set(go.GetComponent<Team>(), "id", (int)team);
        Set(go.GetComponent<Marker>(), "pool", pool);
        Transform capsule = go.transform.Find("Visual");
        if (capsule != null)
        {
            capsule.GetComponent<Renderer>().sharedMaterial = colour;
        }
        else
        {
            // The mannequin: team colour on the body, joints and visor left
            // dark so the shape of the limbs reads against it.
            Transform model = go.transform.Find(CharacterBuilder.ModelName);
            if (model != null)
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial == null || r.sharedMaterial.name == "Mannequin")
                        r.sharedMaterial = colour;
        }
        return go;
    }

    private static void Spawn(Transform parent, TeamId team, Vector3 position, BotRole role, Lane lane)
    {
        GameObject go = new GameObject($"{team} Spawn ({role}, {lane})");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(team == TeamId.Red ? Vector3.forward : Vector3.back);
        SpawnPoint point = go.AddComponent<SpawnPoint>();
        Set(point, "team", (int)team);
        Set(point, "role", (int)role);
        Set(point, "lane", (int)lane);
    }

    /// A box lying across the field, with a cover line through its centre
    /// running along its length. Its forward axis points down the field.
    private static void Bunker(Transform parent, string name, Vector3 groundPosition, float width, float height, Stance stance, Material mat)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = groundPosition;
        Primitive(PrimitiveType.Cube, "Block", root.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, 0.8f), mat, keepCollider: true);
        Transform start = Child("Start", root.transform, new Vector3(-width * 0.5f, 0f, 0f));
        Transform end = Child("End", root.transform, new Vector3(width * 0.5f, 0f, 0f));
        CoverSegment segment = root.AddComponent<CoverSegment>();
        Set(segment, "occupyStance", (int)stance);
        Set(segment, "start", start);
        Set(segment, "end", end);
    }

    private static void Wall(Transform parent, Vector3 position, Vector3 size, Material mat)
    {
        Primitive(PrimitiveType.Cube, "Wall", parent, position, size, mat, keepCollider: true);
    }

    /// Three walkable levels 4 m apart — ground, first floor, open roof — in a
    /// 16 m box east of the field, reached through the gap in the field's east
    /// wall.
    ///
    /// Why it exists: Teleport goes up and down through floors and ceilings as
    /// well as sideways through walls, and a flat arena cannot show that at
    /// all. 4 m storeys mean the 8 m range spans exactly two floors, which is
    /// the case worth getting right. It is also the only place to test falling,
    /// and the vertical half of run-to-cover, which has so far only ever been
    /// tried on one flat surface.
    ///
    /// A child of Field on purpose, because that NavMeshSurface collects its
    /// children: one bake covers field, walkway and all three levels, so cover
    /// upstairs is reachable. A separate surface would have needed links.
    private static void Building(Transform parent, Vector3 origin, Material wallMat, Material floorMat)
    {
        GameObject root = new GameObject("Building");
        root.transform.SetParent(parent, false);
        root.transform.position = origin;
        Transform t = root.transform;

        // Local space: x and z run -8 to 8, floor surfaces at y = 0, 4 and 8.
        // The strip from x = 2 to x = 8 is a stairwell open the full height —
        // the upper slabs stop at x = 2 — so there is a hole to look down, to
        // fall down, and to teleport up through.
        Box(t, "Floor 0", new Vector3(0f, -0.15f, 0f), new Vector3(16f, 0.3f, 16f), floorMat);
        Box(t, "Floor 1", new Vector3(-3f, 3.85f, 0f), new Vector3(10f, 0.3f, 16f), floorMat);
        Box(t, "Roof", new Vector3(-3f, 7.85f, 0f), new Vector3(10f, 0.3f, 16f), floorMat);

        // Ramps, not stairs. A staircase is walkable NavMesh only if every
        // rise still measures under the agent's step height once the bake has
        // voxelised it, which is a gamble at build time; a shallow ramp always
        // bakes. These two sit side by side rather than switching back on the
        // same line, so that neither one's underside is ever a head height
        // above the other's walking surface.
        Ramp(t, "Ramp 0-1", new Vector3(3.5f, 0f, -6.5f), new Vector3(3.5f, 4f, 6.5f), 3f, floorMat);
        Ramp(t, "Ramp 1-2", new Vector3(6.5f, 4f, -6.5f), new Vector3(6.5f, 8f, 6.5f), 3f, floorMat);

        // Each ramp lands beside the slab it leaves and starts beside the slab
        // it arrives at, so crossing a whole floor is the price of going up.
        Box(t, "Landing 1", new Vector3(3.5f, 3.85f, -6.5f), new Vector3(3f, 0.3f, 3f), floorMat);
        Box(t, "Landing 2", new Vector3(3.5f, 7.85f, 6.5f), new Vector3(3f, 0.3f, 3f), floorMat);

        // Three solid sides, 11 m tall, so the top 3 m double as the roof's
        // parapet. Three metres and not one: a jump from the roof puts the
        // feet at 9.2 m and a jump off the roof's own cover at 10.4 m, and
        // anything that can be landed on top of is a way out of the world.
        // The field-facing side is built in bands below.
        Box(t, "Wall East", new Vector3(8.2f, 5.5f, 0f), new Vector3(0.4f, 11f, 16.8f), wallMat);
        Box(t, "Wall North", new Vector3(0f, 5.5f, 8.2f), new Vector3(16.8f, 11f, 0.4f), wallMat);
        Box(t, "Wall South", new Vector3(0f, 5.5f, -8.2f), new Vector3(16.8f, 11f, 0.4f), wallMat);

        // The field-facing wall, in bands: a 1 m sill, a 1.6 m gap to see and
        // shoot through, then the next floor. A hole in one box is a modelling
        // job; a gap between two boxes is not. At ground level the middle 4 m
        // of the sill is left out too, and that is the door. It stops at roof
        // level with no parapet, so the roof's field edge is a step into an
        // 8 m drop — which is the point.
        Box(t, "Sill 0 South", new Vector3(-8.2f, 0.5f, -5.1f), new Vector3(0.4f, 1f, 6.2f), wallMat);
        Box(t, "Sill 0 North", new Vector3(-8.2f, 0.5f, 5.1f), new Vector3(0.4f, 1f, 6.2f), wallMat);
        Box(t, "Lintel 0", new Vector3(-8.2f, 3.3f, 0f), new Vector3(0.4f, 1.4f, 16.8f), wallMat);
        Box(t, "Sill 1", new Vector3(-8.2f, 4.5f, 0f), new Vector3(0.4f, 1f, 16.8f), wallMat);
        Box(t, "Lintel 1", new Vector3(-8.2f, 7.3f, 0f), new Vector3(0.4f, 1.4f, 16.8f), wallMat);

        // Nothing bakes lighting here and the inside sees no sky, so without
        // these two the interior is a black box and nothing can be tested in
        // it at all.
        PointLight(t, "Light Ground", new Vector3(-2f, 3f, 0f), 18f, 1.1f);
        PointLight(t, "Light Floor 1", new Vector3(-2f, 7f, 0f), 18f, 1.1f);

        // Cover on every level. Bunker takes a world position, so the origin
        // has to be added back on.
        Transform inside = Child("Cover", t, Vector3.zero);
        Bunker(inside, "Ground Bunker 1", origin + new Vector3(-4f, 0f, 4f), 3f, 1.2f, Stance.Crouched, wallMat);
        Bunker(inside, "Ground Bunker 2", origin + new Vector3(0f, 0f, -5f), 3f, 1.2f, Stance.Crouched, wallMat);
        Bunker(inside, "Floor 1 Bunker 1", origin + new Vector3(-4f, 4f, -4f), 3f, 1.2f, Stance.Crouched, wallMat);
        Bunker(inside, "Floor 1 Bunker 2", origin + new Vector3(-1f, 4f, 4f), 2f, 1.2f, Stance.Crouched, wallMat);
        Bunker(inside, "Roof Bunker", origin + new Vector3(-3f, 8f, 0f), 3f, 1.2f, Stance.Crouched, wallMat);

        // The one piece of stand-up cover goes on the first floor, under a
        // ceiling, rather than on the open roof. On the roof a 2.4 m block
        // would be a step onto the parapet and out of the world; here the
        // 3.7 m of headroom means the top of it leads nowhere.
        Bunker(inside, "Floor 1 Tower", origin + new Vector3(-6f, 4f, -6f), 1.5f, 2.4f, Stance.Standing, wallMat);
    }

    /// The weapons room: a 12 x 54 m hall west of the field with a 45 m lane
    /// down it, a target that can be put anywhere on that lane, and a screen
    /// that says what the last shot hit and what it cost.
    ///
    /// Why a room of its own, from the test-scene plan: every weapon number is
    /// a function of range, and a bot that shoots back is noise rather than
    /// signal when the thing being measured is a number. The lane used to be
    /// in NetworkArena, which was the wrong home for it — a weapon gets proved
    /// here first and only then asked to survive a wire, and over there the
    /// lane competed with the cover for floor space.
    ///
    /// The target is a body on TeamId.None, which is all a dummy needs to be:
    /// the team rules already treat None as hostile to both sides, so every
    /// shot lands, and RoundManager already skips None when it builds a roster
    /// and ignores eliminations from outside it. So it never ends a round,
    /// never breaks free roam, and needs no flag of its own.
    private static void RangeRoom(Transform parent, Material wallMat, Material floorMat, DamageSettings damage)
    {
        const float laneX = -30f;
        const float firingZ = -24f;
        const int length = 45;
        const float laneWidth = 1.6f;
        const float postX = laneX - laneWidth * 0.5f - 0.2f;
        const float wallY = 2.5f;
        const float wallH = 5f;

        Material pale = MakeMaterial("RangePale", new Color(0.95f, 0.95f, 0.9f));
        Material dark = MakeMaterial("RangeDark", new Color(0.18f, 0.2f, 0.24f));
        Material accent = MakeMaterial("RangeAccent", new Color(0.98f, 0.76f, 0.26f));
        Material plateMat = MakeMaterial("RangePlate", new Color(0.3f, 0.34f, 0.4f));

        Transform room = Child("Range Room", parent, Vector3.zero);

        // The hall. Open topped: a roof would need its own lights, and four
        // 5 m walls already stop anything that can be jumped onto from
        // leaving. OutOfBounds is what catches anyone who manages it anyway.
        Box(room, "Floor", new Vector3(laneX, -0.15f, 0f), new Vector3(12f, 0.3f, 54f), floorMat);
        Wall(room, new Vector3(-36f, wallY, 0f), new Vector3(0.5f, wallH, 54f), wallMat);
        Wall(room, new Vector3(laneX, wallY, -27f), new Vector3(12.5f, wallH, 0.5f), wallMat);
        Wall(room, new Vector3(laneX, wallY, 27f), new Vector3(12.5f, wallH, 0.5f), wallMat);

        // East wall, split for the corridor in from the field at z -8.6..8.6.
        Wall(room, new Vector3(-24f, wallY, -17.8f), new Vector3(0.5f, wallH, 18.4f), wallMat);
        Wall(room, new Vector3(-24f, wallY, 17.8f), new Vector3(0.5f, wallH, 18.4f), wallMat);

        // The corridor itself, from the field's west wall to the hall's east.
        // Reaching from x -24.25 to -15, so it meets the field ground exactly
        // where that ends. An earlier version stopped at -15.75 and left a
        // 0.75 m hole across the doorway -- which with no kill floor is not a
        // cosmetic gap but an OutOfBounds elimination for walking to the range.
        Box(room, "Corridor", new Vector3(-19.6f, -0.15f, 0f), new Vector3(9.3f, 0.3f, 16.8f), floorMat);
        Wall(room, new Vector3(-19.6f, wallY, -8.6f), new Vector3(9.3f, wallH, 0.4f), wallMat);
        Wall(room, new Vector3(-19.6f, wallY, 8.6f), new Vector3(9.3f, wallH, 0.4f), wallMat);

        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
        {
            Debug.LogWarning(
                $"Test arena: no font at {FontPath}, so the range has its marks and its board " +
                "but no numbers or words on either.");
        }

        // The firing line. Stand with your toes on it and every number down
        // the lane is the distance from your feet, which is not the distance
        // from the muzzle -- 0.45 m further forward and 1.6 m up. Close enough
        // to read falloff by, and worth saying before somebody chases the 4%.
        Transform lane = Child("Lane", room, Vector3.zero);
        Primitive(PrimitiveType.Cube, "Firing Line", lane,
            new Vector3(laneX, 0.01f, firingZ), new Vector3(laneWidth + 0.8f, 0.02f, 0.25f), accent);
        Transform firingMark = Child("Firing Mark", lane, new Vector3(laneX, 0f, firingZ));

        for (int metres = 5; metres <= length; metres += 5)
        {
            float z = firingZ + metres;
            bool decade = metres % 10 == 0;

            // A stripe across the lane, wide and pale at each ten and narrow
            // and dark between, so the eye counts in tens without reading.
            Primitive(PrimitiveType.Cube, $"Mark {metres}", lane,
                new Vector3(laneX, 0.01f, z),
                new Vector3(laneWidth, 0.02f, decade ? 0.22f : 0.1f),
                decade ? pale : dark);

            // And a post beside it, because a mark on the floor is useless at
            // range: at 40 m a 0.22 m stripe is two pixels, and a 2 m post is
            // still a post.
            float height = decade ? 2f : 1f;
            Primitive(PrimitiveType.Cube, $"Post {metres}", lane,
                new Vector3(postX, height * 0.5f, z), new Vector3(0.12f, height, 0.12f),
                decade ? accent : dark);

            // A band at exactly 1 m up each tall post. The drop figures are in
            // metres and a body is 1.8 m, so one known height standing in the
            // scene turns "that went low" into a number.
            if (decade)
            {
                Primitive(PrimitiveType.Cube, $"Metre {metres}", lane,
                    new Vector3(postX, 1f, z), new Vector3(0.2f, 0.05f, 0.2f), pale);
            }

            if (font != null)
            {
                // Identity rotation, not turned to "face" the reader. A TMP
                // mesh reads along its own +x and it is the camera looking
                // along its +z that sees it the right way round, so a reader
                // on the firing line looking north wants exactly identity --
                // 180 degrees mirrors every digit and 10 comes out as a
                // backwards 01.
                WorldLabel(lane, $"Label {metres}", font, metres.ToString(), 5f,
                    new Vector3(postX, height + 0.4f, z), Quaternion.identity,
                    new Color(0.99f, 0.93f, 0.78f));
            }
        }

        GameObject target = MakeDummy(room, damage, new Vector3(laneX, 0f, firingZ + 10f));
        TargetDummy dummy = target.GetComponent<TargetDummy>();

        ShootingRange range = room.gameObject.AddComponent<ShootingRange>();
        Set(range, "dummy", target.transform);
        Set(range, "firingLine", firingMark);
        Set(range, "direction", Vector3.forward);
        Set(range, "distance", 10f);

        RangeBoard board = BuildBoard(room, font, dummy, range, laneX, firingZ);
        BuildPlates(room, font, plateMat, dummy, range, firingZ);

        if (board == null)
            Debug.LogWarning("Test arena: the range board was not built, so hits will not be reported in the room.");
    }

    /// The target: a body with hitboxes and health and nothing else. No
    /// movement, no input, no AI, no EliminationHandler — a test instrument
    /// that moved or shot back would be measuring itself.
    ///
    /// On the humanoid body the Animator is switched off deliberately, which
    /// leaves the mannequin in the T-pose its hitboxes were fitted in. That is
    /// not a limitation, it is the point: arms straight out are clear of the
    /// torso, so HitZone.Arm is reachable by aiming at an arm, and the 0.75
    /// multiplier can finally be read rather than assumed.
    private static GameObject MakeDummy(Transform parent, DamageSettings damage, Vector3 position)
    {
        bool humanoid = HumanoidBodies && mannequinAvatar != null;

        GameObject root = new GameObject("Target Dummy");
        root.transform.SetParent(parent, false);

        // A capsule body's pivot is its centre with feet at y -1; the
        // mannequin's origin is its feet. Same floor, two different offsets.
        root.transform.localPosition = position + (humanoid ? Vector3.zero : Vector3.up);
        root.transform.localRotation = Quaternion.LookRotation(Vector3.back);

        GameObject model;
        if (humanoid)
        {
            // DELIBERATELY the mannequin, not the imported character, even
            // when there is one. The dummy's T-pose is load-bearing: its
            // Animator is switched off below so it stands in the pose its
            // hitboxes were fitted in, and arms straight out are the only
            // reason HitZone.Arm is reachable by aiming at an arm. The
            // builder builds the mannequin T-posed, so that is guaranteed; an
            // imported model is in whatever pose it was downloaded in, and an
            // A-posed one tucks its arms against the torso and quietly turns
            // the arm zone back into something nothing can hit.
            //
            // It also keeps a reference body in the scene: with the players
            // swapped over, the dummy is the last thing still showing what
            // the generated skeleton looks like, which is useful when a
            // retarget goes wrong.
            model = CharacterBuilder.MakeMannequin(
                root.transform, mannequinMaterial, jointMaterial, false, HitboxLayer,
                mannequinAvatar, characterClips);

            Animator animator = model.GetComponent<Animator>();
            if (animator != null)
                animator.enabled = false;
        }
        else
        {
            model = Child("Body", root.transform, Vector3.zero).gameObject;
            Primitive(PrimitiveType.Capsule, "Visual", model.transform, Vector3.zero, Vector3.one, null);
            HitboxBox(model.transform, HitZone.Legs, new Vector3(0f, -0.55f, 0f), new Vector3(0.5f, 0.9f, 0.4f));
            HitboxBox(model.transform, HitZone.Torso, new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.7f, 0.4f));
            HitboxSphere(model.transform, HitZone.Head, new Vector3(0f, 0.75f, 0f), 0.15f);
        }

        Combatant combatant = root.AddComponent<Combatant>(); // adds Health and Team
        Set(combatant, "hitboxRoot", model);
        Set(combatant, "visual", model);

        // TeamId.None is the whole trick. Hostile to both sides, so every shot
        // lands; outside every roster, so no round ever waits on it.
        Set(root.GetComponent<Team>(), "id", (int)TeamId.None);

        Health health = root.GetComponent<Health>();
        Set(health, "maxHealth", 100f);

        // Without the shared DamageSettings every zone counts the same, and
        // the board would read 20 for a head shot and look like the zones were
        // broken when it is the wiring that is.
        Set(health, "damage", damage);

        root.AddComponent<TargetDummy>();

        // The zone draw is on here, unlike on the field's bodies. "How much of
        // what I can see can I hit" is the question this room exists to
        // answer, so the answer should be visible without ticking anything.
        // alwaysOn, so the global Hit Zones option does not switch off the
        // one body whose zones are the point of the room it stands in.
        HitboxView dummyZones = root.AddComponent<HitboxView>();
        Set(dummyZones, "alwaysOn", true);
        return root;
    }

    /// The screen at the firing line, plus the one word on the far wall.
    private static RangeBoard BuildBoard(
        Transform room, TMP_FontAsset font, TargetDummy dummy, ShootingRange range, float laneX, float firingZ)
    {
        Material panelMat = MakeMaterial("RangeBoardPanel", new Color(0.08f, 0.09f, 0.11f));

        Vector3 boardAt = new Vector3(laneX - 3.6f, 2f, firingZ + 2.5f);
        Vector3 eye = new Vector3(laneX, 1.6f, firingZ);

        // Turned to face whoever is standing on the firing line. Built from
        // the two positions rather than a hand-written angle, so moving either
        // keeps the board readable.
        Transform holder = Child("Board", room, boardAt);
        holder.localRotation = Quaternion.LookRotation((boardAt - eye).normalized, Vector3.up);

        // The panel sits behind the text from the reader's side: a TMP mesh is
        // read from its -z face, so +z is away from the reader.
        Primitive(PrimitiveType.Cube, "Panel", holder, new Vector3(0f, 0f, 0.08f),
            new Vector3(3.6f, 2.4f, 0.12f), panelMat);

        RangeBoard board = room.gameObject.AddComponent<RangeBoard>();
        Set(board, "dummy", dummy);
        Set(board, "range", range);

        if (font == null)
            return board;

        Set(board, "zoneLabel", WorldLabel(holder, "Zone", font, "NO HITS", 7.5f,
            new Vector3(0f, 0.68f, 0f), Quaternion.identity, Color.white, new Vector2(3.4f, 1f)));
        Set(board, "shotLabel", WorldLabel(holder, "Shot", font, string.Empty, 3f,
            new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Color(0.9f, 0.92f, 0.95f), new Vector2(3.4f, 0.5f)));
        Set(board, "healthLabel", WorldLabel(holder, "Health", font, string.Empty, 3f,
            new Vector3(0f, -0.38f, 0f), Quaternion.identity, Color.white, new Vector2(3.4f, 0.5f)));
        Set(board, "tallyLabel", WorldLabel(holder, "Tally", font, string.Empty, 2.1f,
            new Vector3(0f, -0.88f, 0f), Quaternion.identity, new Color(0.62f, 0.66f, 0.72f), new Vector2(3.4f, 0.8f)));

        // One word, 1.8 m tall, on the wall behind the target. A line of
        // statistics at 45 m is a grey smudge; "HEAD" is not. Identity
        // rotation for the same reason the lane numbers use it.
        Set(board, "farLabel", WorldLabel(room, "Far Zone", font, "READY", 18f,
            new Vector3(laneX, 3.4f, 26.6f), Quaternion.identity, Color.white, new Vector2(11f, 2.4f)));

        return board;
    }

    /// The controls: plates you shoot. On the east wall at the firing line, so
    /// working the range means turning right and shooting, well clear of
    /// anything downrange.
    private static void BuildPlates(
        Transform room, TMP_FontAsset font, Material plateMat, TargetDummy dummy, ShootingRange range, float firingZ)
    {
        Transform bank = Child("Plates", room, Vector3.zero);

        // Facing west into the room: a label is read from its -z side, so +z
        // points east, away from the reader standing on the lane.
        Quaternion facing = Quaternion.LookRotation(Vector3.right, Vector3.up);

        int[] metres = { 5, 10, 15, 20, 25, 30, 35, 40, 45 };
        for (int i = 0; i < metres.Length; i++)
        {
            float z = firingZ - 2.6f + i * 0.72f;
            Plate(bank, font, plateMat, $"Set {metres[i]} m", metres[i].ToString(), new Vector3(-24.3f, 1.45f, z),
                facing, range, dummy, RangePlate.Action.SetDistance, metres[i]);
        }

        Plate(bank, font, plateMat, "Reset Tally", "CLR", new Vector3(-24.3f, 2.3f, firingZ - 1.2f),
            facing, range, dummy, RangePlate.Action.ResetTally, 0f);
        Plate(bank, font, plateMat, "Stand Up", "UP", new Vector3(-24.3f, 2.3f, firingZ - 0.2f),
            facing, range, dummy, RangePlate.Action.Stand, 0f);
    }

    private static void Plate(
        Transform parent, TMP_FontAsset font, Material mat, string name, string caption, Vector3 position,
        Quaternion facing, ShootingRange range, TargetDummy dummy, RangePlate.Action action, float metres)
    {
        GameObject go = Primitive(PrimitiveType.Cube, name, parent, position,
            new Vector3(0.1f, 0.62f, 0.62f), mat, keepCollider: true);

        RangePlate plate = go.AddComponent<RangePlate>();
        Set(plate, "range", range);
        Set(plate, "dummy", dummy);
        Set(plate, "action", (int)action);
        Set(plate, "metres", metres);

        if (font != null)
        {
            WorldLabel(parent, $"{name} Label", font, caption, 3.4f,
                position + new Vector3(-0.1f, 0f, 0f), facing, new Color(0.95f, 0.95f, 0.92f),
                new Vector2(1f, 0.6f));
        }
    }

    /// A TextMeshPro standing in the world rather than on a canvas, because
    /// the whole value of these is being at a known place in the room.
    ///
    /// Two details it needs that a UI label does not: the RectTransform has to
    /// exist before the component is added, TMP_Text being a Graphic that
    /// requires one; and the rect is in metres here, so TMP's default 20 x 5
    /// would be a twenty-metre label.
    private static TextMeshPro WorldLabel(
        Transform parent, string name, TMP_FontAsset font, string text, float size,
        Vector3 localPosition, Quaternion localRotation, Color colour, Vector2 rect = default)
    {
        var holder = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(parent, false);
        holder.sizeDelta = rect == default ? new Vector2(3f, 1f) : rect;

        TextMeshPro label = holder.gameObject.AddComponent<TextMeshPro>();
        label.font = font;
        label.SetText(text);

        // Roughly ten font-size units to the metre, so 5 is half-metre
        // numerals and 18 is a word readable from the far end of the lane.
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = colour;

        holder.localPosition = localPosition;
        holder.localRotation = localRotation;
        return label;
    }

    private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Material mat) =>
        Primitive(PrimitiveType.Cube, name, parent, centre, size, mat, keepCollider: true);

    /// A sloped plank between two walking surfaces. The two points given are
    /// where feet land, not where the box's centre line goes, so the half
    /// thickness comes off both: otherwise every ramp ends 15 cm above the
    /// floor it is supposed to meet, and a lip that size catches a
    /// CharacterController.
    private static void Ramp(Transform parent, string name, Vector3 bottomSurface, Vector3 topSurface, float width, Material mat)
    {
        const float thickness = 0.3f;
        Vector3 drop = new Vector3(0f, thickness * 0.5f, 0f);
        Vector3 bottom = bottomSurface - drop;
        Vector3 top = topSurface - drop;
        Vector3 delta = top - bottom;

        GameObject go = Box(parent, name, (bottom + top) * 0.5f, new Vector3(width, thickness, delta.magnitude), mat);

        // LookRotation puts local +z along the slope and squares world up
        // against it, which leaves local y normal to the plank and local x
        // level. That is exactly a ramp, as long as the slope is not vertical.
        go.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
    }

    private static void PointLight(Transform parent, string name, Vector3 localPosition, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;

        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    // ---------------------------------------------------------------- helpers

    private static Transform Child(string name, Transform parent, Vector3 localPosition)
    {
        Transform t = new GameObject(name).transform;
        if (parent != null)
            t.SetParent(parent, false);
        t.localPosition = localPosition;
        return t;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material mat, bool keepCollider = false)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null)
            go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        if (!keepCollider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        if (mat != null)
            go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    /// A row of price pips along the bottom of a slot tile, laid out left to
    /// right. AbilitySlotTile turns on as many as the price needs and leaves
    /// the rest off, so the row is built once at its longest. Never raycast
    /// targets: they sit on the face of a tile that is itself the tap target.
    private static Image[] PipRow(RectTransform parent, string name, float fromBottom, int count)
    {
        Image[] pips = new Image[count];
        for (int i = 0; i < count; i++)
        {
            RectTransform rect = new GameObject($"{name} {i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(7f, 7f);
            rect.anchoredPosition = new Vector2(9f + i * 10f, fromBottom);

            Image image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            pips[i] = image;
        }

        return pips;
    }

    /// A TextMesh Pro label, parented and configured but not positioned:
    /// every caller wants a different corner, and a helper that guessed
    /// would only be argued with.
    ///
    /// Never a raycast target. Nothing on this HUD is read by pointing at
    /// the words, and an ability name is a wide invisible rectangle lying
    /// across the touch look area — it would swallow the drag that turns
    /// the camera.
    private static TextMeshProUGUI Label(
        RectTransform parent, string name, TMP_FontAsset font, float size, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);

        // Left unset if the font is missing, so TMP falls back to the one in
        // its own settings rather than drawing nothing.
        if (font != null)
            text.font = font;

        text.fontSize = size;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.SetText(string.Empty);
        return text;
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    private static SerializedProperty Prop(SerializedObject so, string field)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
            Debug.LogError($"TestArenaBuilder: {so.targetObject.GetType().Name} has no serialized field '{field}'.");
        return p;
    }

    private static void Apply(Object target, string field, System.Action<SerializedProperty> write)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = Prop(so, field);
        if (p == null)
            return;
        write(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(Object target, string field, Object value) => Apply(target, field, p => p.objectReferenceValue = value);
    private static void Set(Object target, string field, float value) => Apply(target, field, p => p.floatValue = value);
    private static void Set(Object target, string field, int value) => Apply(target, field, p => p.intValue = value);
    private static void Set(Object target, string field, Vector3 value) => Apply(target, field, p => p.vector3Value = value);
    private static void Set(Object target, string field, Vector2 value) => Apply(target, field, p => p.vector2Value = value);
    private static void Set(Object target, string field, bool value) => Apply(target, field, p => p.boolValue = value);
    private static void SetMask(Object target, string field, int mask) => Apply(target, field, p => p.intValue = mask);

    private static void SetArray(Object target, string field, Object[] values)
    {
        Apply(target, field, p =>
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        });
    }
}
