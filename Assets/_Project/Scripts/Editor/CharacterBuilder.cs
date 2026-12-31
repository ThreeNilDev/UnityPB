using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/*
 * The humanoid body: a jointed mannequin with a real humanoid Avatar, an
 * Animator controller laid out for locomotion and cast gestures, and
 * hitboxes on its bones.
 *
 * Why a generated mannequin rather than waiting for a downloaded character:
 * the Avatar is what makes clips interchangeable. Unity retargets any
 * humanoid clip — Mixamo, a Kinect capture, an Asset Store pack — onto any
 * humanoid Avatar, so once the body has one, swapping in animation is a drag
 * in the inspector and never a code change. A mannequin built here has one
 * today, with nothing to download and nothing for git to store but text.
 * Replace the mesh with a real character later and the controller, the
 * clips and the hitbox fitter all carry over.
 *
 * What it makes, under Assets/_Project:
 *
 *   Characters/Mannequin.asset             the humanoid Avatar
 *   Animation/Slots/*.anim                 one empty stand-in clip per slot
 *   Animation/Character.controller         the state machine (rebuilt each time)
 *   Animation/UpperBody.mask               arms, chest and head: the gesture layer
 *   Animation/CharacterClips.overrideController
 *                                          where real clips go. Created once and
 *                                          never overwritten: a rebuild keeps
 *                                          every clip assigned in it.
 *
 * The stand-in clips are what the override controller's slots are keyed by,
 * so they are created only if missing. Regenerating them would give them new
 * GUIDs and silently empty every slot Chris had filled.
 */
public static class CharacterBuilder
{
    private const string Root = "Assets/_Project";
    private const string CharacterDir = Root + "/Characters";
    private const string AnimDir = Root + "/Animation";
    private const string SlotDir = AnimDir + "/Slots";
    private const string AvatarPath = CharacterDir + "/Mannequin.asset";
    private const string ControllerPath = AnimDir + "/Character.controller";
    private const string MaskPath = AnimDir + "/UpperBody.mask";
    private const string OverridePath = AnimDir + "/CharacterClips.overrideController";

    public const string ModelName = "Model";

    /// Load the two generated assets rather than regenerate them.
    ///
    /// NetworkArenaBuilder wants the same Avatar and the same clips TestArena
    /// uses, and must not call MakeAvatar or MakeAnimation to get them:
    /// MakeAvatar deletes and recreates the asset at its path, which hands it
    /// a new GUID, and every reference to the old one -- TestArena's bodies,
    /// the committed Player prefab -- would come back as None. Loading is the
    /// only safe way for a second builder to reuse them.
    ///
    /// Null if TestArena has never been built in this clone. Callers warn
    /// rather than assume, the same as they do for the weapon and the zone
    /// multipliers.
    public static Avatar LoadAvatar() => AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);

    public static RuntimeAnimatorController LoadClips() =>
        AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(OverridePath);

    // --------------------------------------------- the imported character

    /// The imported character model, when the project has one.
    ///
    /// One named file rather than "whatever model is in the Characters
    /// folder". A search would silently change which body the game uses the
    /// moment a second model appeared, and that is not hypothetical: the
    /// animation pack Chris downloaded brings its own character
    /// (Ch17_nonPBR) alongside the clips.
    public const string CharacterModelPath = CharacterDir + "/Human.fbx";

    public static GameObject LoadCharacterModel() =>
        AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);

    /// One imported character under `parent`, in place of the mannequin.
    /// Null when there is no model file, which is the signal to fall back.
    ///
    /// It brings its own Avatar and its own meshes, so this takes neither the
    /// generated Avatar nor any material: an Avatar describes the skeleton it
    /// was built from, and the mannequin's Avatar describes the mannequin.
    /// Putting that one on a Mixamo rig would not retarget, it would simply
    /// not match.
    ///
    /// `capsuleBottom` is where the body's collider ends, in the body's own
    /// space: minus half the CharacterController's height offline, and 0 over
    /// the wire, where the KCC's origin is already the feet.
    ///
    /// `feetY` comes back as where the model root has to sit for the soles to
    /// land there, and it is MEASURED rather than assumed. The mannequin's
    /// -1.08 is a fact about the mannequin and not about bodies in general:
    /// its foot boxes hang 8 cm below its own root, so a model whose origin
    /// is already at its soles -- which every Mixamo download is -- wants
    /// -1.00, and sinks 8 cm into the floor if it is handed the mannequin's
    /// number. That is a whole foot, and it is exactly the kind of constant
    /// that gets copied forward because it worked once.
    ///
    /// `fitHitboxes` false for the networked body, for the same reason
    /// MakeMannequin takes it. See that method.
    public static GameObject MakeCharacter(
        Transform parent, bool firstPerson, int hitboxLayer,
        RuntimeAnimatorController controller, float capsuleBottom,
        out float feetY, Material tint = null, bool fitHitboxes = true)
    {
        feetY = capsuleBottom;

        ExtractCharacterTextures();

        GameObject asset = LoadCharacterModel();
        if (asset == null)
            return null;

        GameObject model = PrefabUtility.InstantiatePrefab(asset, parent) as GameObject;
        if (model == null)
        {
            Debug.LogWarning(
                $"CharacterBuilder: could not instantiate {CharacterModelPath}; "
                + "falling back to the mannequin.");
            return null;
        }

        // Named "Model" like the mannequin. Nothing downstream should have to
        // know which of the two it got.
        model.name = ModelName;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();

        if (animator.avatar == null)
            animator.avatar = LoadCharacterAvatar();

        animator.runtimeAnimatorController = controller;

        // Both of these are also forced by CharacterAnimator at runtime. They
        // are set here as well so the prefab is right in the inspector, and
        // because a body with no CharacterAnimator -- the range dummy -- gets
        // no second chance. AlwaysAnimate is the one that matters: an Animator
        // that culls off-screen freezes its bones, the hitboxes ride those
        // bones, and bots shoot each other off-screen.
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (animator.avatar == null || !animator.avatar.isHuman)
        {
            Debug.LogWarning(
                $"CharacterBuilder: {CharacterModelPath} has no humanoid Avatar, so not one "
                + "clip will retarget onto it and the body will stand in its bind pose. Set "
                + "its Rig to Humanoid and Avatar Definition to Create From This Model, and "
                + "check the Avatar configures without errors.",
                model);
        }
        else if (fitHitboxes)
        {
            // Fitted in whatever rest pose the model was imported in, which
            // has to be a T-pose: the fitter orients every box from where the
            // bones actually are, so an A-pose puts the arm boxes at an angle
            // through the chest. It is rig-agnostic, not pose-agnostic.
            int made = BoneHitboxFitter.Fit(
                model.transform, BoneHitboxFitter.BoneLookup(animator), hitboxLayer);

            if (made == 0)
            {
                Debug.LogWarning(
                    $"CharacterBuilder: fitted no hitboxes to {CharacterModelPath}. Its Avatar "
                    + "maps no bones this recognises, so nothing on this body can be shot.",
                    model);
            }
        }

        if (firstPerson)
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

        ConvertToDissolve(model, tint, ModelHeight(model, animator));

        feetY = capsuleBottom + DropBelowRoot(model, animator);
        return model;
    }


    /// Pulls the character FBX's embedded textures out onto disk, once.
    ///
    /// **An embedded texture is not an imported texture**, and that is the
    /// trap. A Mixamo character arrives with its maps inside the .fbx, and
    /// Unity does NOT import them as sub-assets: the embedded material
    /// references nothing until somebody presses Extract Textures, so the
    /// character renders as a flat untextured tint and the only clue is that
    /// it looks wrong. No warning, no missing-asset marker, no magenta.
    /// Chris found it from the front: *"the character is all yellow"*.
    ///
    /// Done here rather than asked for in a doc because it is one API call and
    /// a doc is a thing somebody has to read. Idempotent by the folder: once
    /// the textures are on disk the FBX remaps to them through externalObjects
    /// and there is nothing left to pull out.
    private static void ExtractCharacterTextures()
    {
        ModelImporter importer =
            AssetImporter.GetAtPath(CharacterModelPath) as ModelImporter;
        if (importer == null)
            return;

        string folder = CharacterDir + "/Textures";
        if (AssetDatabase.IsValidFolder(folder)
            && AssetDatabase.FindAssets("t:Texture", new[] { folder }).Length > 0)
            return;

        EnsureFolder(folder);

        if (!importer.ExtractTextures(folder))
        {
            // Nothing embedded. Delete the folder again rather than leave an
            // empty one that makes the test above lie next build.
            AssetDatabase.DeleteAsset(folder);
            return;
        }

        AssetDatabase.Refresh();
        importer.SaveAndReimport();

        Debug.Log(
            $"CharacterBuilder: pulled the embedded textures out of {CharacterModelPath} into "
            + $"{folder}. Until now the character was untextured -- an embedded texture is not "
            + "an imported one, and nothing says so.");
    }

    /// Puts the model's own materials onto the dissolve shader, keeping their
    /// textures, so an imported character arrives in a teleport the same way
    /// the mannequin does.
    ///
    /// The mannequin gets this for free: its materials are generated, so
    /// MakeBodyMaterial simply makes them on the dissolve shader in the first
    /// place. An imported model brings its own, on whatever shader the FBX
    /// importer chose, and `DissolveWriter` setting `_Dissolve` on a Standard
    /// material is silently ignored -- no error, no effect, which is the
    /// worst of both.
    ///
    /// New assets, never an edit of the FBX's embedded materials: those are
    /// sub-assets of the model file and are regenerated on every reimport, so
    /// a change to one is lost the next time the FBX is touched.
    ///
    /// `_MainTex` is copied across, which is the whole reason this is a
    /// conversion rather than a replacement -- a character tinted flat red is
    /// a mannequin with extra steps. The tint multiplies over the texture, so
    /// teams still read.
    private static void ConvertToDissolve(GameObject model, Material tint, float height)
    {
        Shader dissolve = Shader.Find("UnityPB/Dissolve");
        if (dissolve == null)
        {
            Debug.LogWarning(
                "CharacterBuilder: no UnityPB/Dissolve shader, so the imported character keeps "
                + "its own materials and will not dissolve on arrival. Check the console for a "
                + "compile error in Assets/_Project/Shaders/Dissolve.shader -- a shader that "
                + "fails to compile is simply not found.");
            return;
        }

        EnsureFolder(Root + "/Materials");

        string variant = tint != null ? tint.name : "Body";
        Color colour = tint != null ? tint.color : Color.white;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] source = renderer.sharedMaterials;
            Material[] swapped = new Material[source.Length];

            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == null)
                    continue;

                // Already ours, from a previous build. Nothing to copy from
                // and nothing to do.
                if (source[i].shader == dissolve)
                {
                    swapped[i] = source[i];
                    continue;
                }

                string path = $"{Root}/Materials/Character_{variant}_{source[i].name}.mat";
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

                if (source[i].HasProperty("_MainTex"))
                    mat.SetTexture("_MainTex", source[i].GetTexture("_MainTex"));

                mat.color = colour;

                // Written every build, never left to the shader defaults: a
                // material keeps its own serialised copy of every value, so a
                // material made before one of these properties existed holds
                // the old number for ever. Same trap as the crouch speed.
                //
                // The numbers are the body's, from MakeBodyMaterial: 0.22 of
                // edge because 0.12 of a body burning for 0.3 s is not enough
                // to see, and full sparkle. The sweep is the one thing that
                // has to be measured rather than copied -- it is in METRES,
                // and a sweep from 0 to 1.8 on a body that is 1.6 m tall
                // never reaches its head.
                mat.SetFloat("_EdgeWidth", 0.22f);
                mat.SetFloat("_Sparkle", 1f);
                mat.SetFloat("_SweepBottom", 0f);
                mat.SetFloat("_SweepTop", Mathf.Max(0.1f, height));

                EditorUtility.SetDirty(mat);
                swapped[i] = mat;
            }

            renderer.sharedMaterials = swapped;
        }
    }

    /// The model's height, feet to the top of its head, from the Avatar's own
    /// bones. Used for the dissolve's sweep, which is in metres.
    private static float ModelHeight(GameObject model, Animator animator)
    {
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            return 1.8f;

        Transform head = BoneHitboxFitter.BoneLookup(animator)(HumanBodyBones.Head);
        if (head == null)
            return 1.8f;

        // The head BONE is the base of the skull, so the top of the head is
        // some way above it. A fifth is the usual proportion and it only has
        // to be close: this is the top of a fade, not a collider.
        float toHeadBone = head.position.y - model.transform.position.y;
        return Mathf.Max(0.1f, toHeadBone * 1.2f);
    }
    /// How far the model's feet are below its own root, in metres, in the
    /// rest pose it was imported in. Zero for a model whose origin is already
    /// the floor, which is what every Mixamo download is.
    ///
    /// Measured from the FOOT BONES, through the Avatar, and not from
    /// renderer bounds -- which is what this did first and got wrong. A
    /// SkinnedMeshRenderer's `bounds` in edit mode is the importer's
    /// precomputed box: anchored to the root BONE, which on a Mixamo rig is
    /// the hips rather than the model root, inflated for animation, and never
    /// corrected because no Animator has evaluated a frame yet. On Human.fbx
    /// it reported 13.3 cm of drop for a model whose feet are at its origin,
    /// and both builders wrote that into feetY.
    ///
    /// Bones are a fact about the skeleton and are already positioned in the
    /// rest pose, so there is nothing to evaluate and nothing to inflate.
    private static float DropBelowRoot(GameObject model, Animator animator)
    {
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            return 0f;

        System.Func<HumanBodyBones, Transform> bone = BoneHitboxFitter.BoneLookup(animator);

        // Toes where there are any, ankles otherwise. Neither is the sole --
        // an ankle sits about 8 cm above the floor -- so this deliberately
        // UNDER-measures rather than over: a body standing a couple of
        // centimetres proud of the floor reads as nothing, and a body sunk
        // the same distance has its feet inside it.
        float lowest = float.MaxValue;
        foreach (HumanBodyBones role in FootBones)
        {
            Transform t = bone(role);
            if (t != null)
                lowest = Mathf.Min(lowest, t.position.y);
        }

        if (lowest > float.MaxValue * 0.5f)
        {
            Debug.LogWarning(
                $"CharacterBuilder: {CharacterModelPath} maps no foot or toe bones, so how far "
                + "its feet sit below its root cannot be measured and 0 is assumed. If the body "
                + "stands in the floor or above it, that is where to look.",
                model);
            return 0f;
        }

        float drop = Mathf.Max(0f, model.transform.position.y - lowest);

        Debug.Log(
            $"CharacterBuilder: {System.IO.Path.GetFileName(CharacterModelPath)} has its lowest "
            + $"foot bone {(model.transform.position.y - lowest):0.###} m below its own root, so "
            + $"the model drops {drop:0.###} m into the body. 0 means the model is rooted at the "
            + "floor, which is what a Mixamo download should be.");

        return drop;
    }

    /// Lowest-standing bones a humanoid Avatar can offer, toes first.
    private static readonly HumanBodyBones[] FootBones =
    {
        HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
    };

    /// The Avatar the model file carries. It is a sub-asset of the FBX rather
    /// than an asset of its own, which is why this is a scan and not a load.
    private static Avatar LoadCharacterAvatar()
    {
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(CharacterModelPath))
            if (sub is Avatar found)
                return found;

        return null;
    }

    // ------------------------------------------------------------ skeleton

    private struct BoneSpec
    {
        public string Name, Parent, Human;
        public Vector3 Local;
        public BoneSpec(string name, string parent, Vector3 local) { Name = name; Parent = parent; Human = name; Local = local; }
    }

    // T-pose, feet at the origin, +Z forward. Head bone at 1.6 m, eyes at
    // about 1.7 — the standing camera height — and every bone at identity
    // rotation, which is what PlaceholderPose's angles assume. The names are
    // Unity's humanoid bone names, so the Avatar maps them one to one.
    private static readonly BoneSpec[] Bones =
    {
        new BoneSpec("Hips", null, new Vector3(0f, 0.95f, 0f)),
        new BoneSpec("Spine", "Hips", new Vector3(0f, 0.10f, 0f)),
        new BoneSpec("Chest", "Spine", new Vector3(0f, 0.22f, 0f)),
        new BoneSpec("Neck", "Chest", new Vector3(0f, 0.23f, 0f)),
        new BoneSpec("Head", "Neck", new Vector3(0f, 0.10f, 0f)),
        new BoneSpec("LeftShoulder", "Chest", new Vector3(-0.06f, 0.18f, 0f)),
        new BoneSpec("LeftUpperArm", "LeftShoulder", new Vector3(-0.12f, 0f, 0f)),
        new BoneSpec("LeftLowerArm", "LeftUpperArm", new Vector3(-0.28f, 0f, 0f)),
        new BoneSpec("LeftHand", "LeftLowerArm", new Vector3(-0.25f, 0f, 0f)),
        new BoneSpec("RightShoulder", "Chest", new Vector3(0.06f, 0.18f, 0f)),
        new BoneSpec("RightUpperArm", "RightShoulder", new Vector3(0.12f, 0f, 0f)),
        new BoneSpec("RightLowerArm", "RightUpperArm", new Vector3(0.28f, 0f, 0f)),
        new BoneSpec("RightHand", "RightLowerArm", new Vector3(0.25f, 0f, 0f)),
        new BoneSpec("LeftUpperLeg", "Hips", new Vector3(-0.10f, -0.05f, 0f)),
        new BoneSpec("LeftLowerLeg", "LeftUpperLeg", new Vector3(0f, -0.42f, 0f)),
        new BoneSpec("LeftFoot", "LeftLowerLeg", new Vector3(0f, -0.40f, 0f)),
        new BoneSpec("LeftToes", "LeftFoot", new Vector3(0f, -0.06f, 0.12f)),
        new BoneSpec("RightUpperLeg", "Hips", new Vector3(0.10f, -0.05f, 0f)),
        new BoneSpec("RightLowerLeg", "RightUpperLeg", new Vector3(0f, -0.42f, 0f)),
        new BoneSpec("RightFoot", "RightLowerLeg", new Vector3(0f, -0.40f, 0f)),
        new BoneSpec("RightToes", "RightFoot", new Vector3(0f, -0.06f, 0.12f)),
    };

    private static Dictionary<string, Transform> MakeSkeleton(Transform model)
    {
        Dictionary<string, Transform> made = new Dictionary<string, Transform>();
        foreach (BoneSpec spec in Bones)
        {
            Transform t = new GameObject(spec.Name).transform;
            t.SetParent(spec.Parent == null ? model : made[spec.Parent], false);
            t.localPosition = spec.Local;
            t.localRotation = Quaternion.identity;
            made[spec.Name] = t;
        }
        return made;
    }

    // ------------------------------------------------------------ avatar

    /// Builds the humanoid Avatar from a throwaway copy of the skeleton and
    /// saves it. Rebuilt every time: it is deterministic, and nothing keys
    /// off its GUID but the prefabs, which are rebuilt alongside it.
    public static Avatar MakeAvatar()
    {
        EnsureFolder(CharacterDir);

        GameObject temp = new GameObject(ModelName);
        try
        {
            Dictionary<string, Transform> bones = MakeSkeleton(temp.transform);

            List<HumanBone> human = new List<HumanBone>();
            foreach (BoneSpec spec in Bones)
            {
                HumanBone hb = new HumanBone { boneName = spec.Name, humanName = spec.Human };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }

            List<SkeletonBone> skeleton = new List<SkeletonBone>
            {
                new SkeletonBone { name = ModelName, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one },
            };
            foreach (BoneSpec spec in Bones)
            {
                Transform t = bones[spec.Name];
                skeleton.Add(new SkeletonBone { name = spec.Name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one });
            }

            HumanDescription description = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false,
            };

            Avatar avatar = AvatarBuilder.BuildHumanAvatar(temp, description);
            avatar.name = "Mannequin";
            if (!avatar.isValid || !avatar.isHuman)
                Debug.LogError("CharacterBuilder: the mannequin Avatar did not come out as a valid humanoid. Clips will not play on it; the placeholder pose still will.");

            AssetDatabase.DeleteAsset(AvatarPath);
            AssetDatabase.CreateAsset(avatar, AvatarPath);
            return avatar;
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    // ------------------------------------------------------------ the body

    /// One mannequin under `parent`, feet at the parent's origin until
    /// CharacterAnimator moves it. `firstPerson` makes it cast shadows only,
    /// so the local player is not looking out through the inside of their
    /// own head and arms.
    ///
    /// `fitHitboxes` false gives a mannequin that is only something to look
    /// at. The networked body asks for that: its pose is driven by
    /// PlaceholderPose, which runs off Time.deltaTime in LateUpdate and so is
    /// a different pose on every machine. Hitboxes hung on those bones would
    /// be in a different place on the shooter's screen than on the host's,
    /// which is exactly the bug lag compensation exists to prevent. Until
    /// Fusion's lag compensation is wired up, the net body keeps its three
    /// static capsules and this adds the meshes around them.
    public static GameObject MakeMannequin(Transform parent, Material bodyMat, Material jointMat, bool firstPerson, int hitboxLayer, Avatar avatar, RuntimeAnimatorController controller, bool fitHitboxes = true)
    {
        GameObject model = new GameObject(ModelName);
        model.transform.SetParent(parent, false);
        Dictionary<string, Transform> b = MakeSkeleton(model.transform);

        // Fit the hitboxes now, in the T-pose, before any mesh is hung on.
        if (fitHitboxes)
        {
            Dictionary<HumanBodyBones, Transform> byRole = new Dictionary<HumanBodyBones, Transform>();
            foreach (BoneSpec spec in Bones)
                if (System.Enum.TryParse(spec.Human, out HumanBodyBones role))
                    byRole[role] = b[spec.Name];
            BoneHitboxFitter.Fit(model.transform, r => byRole.TryGetValue(r, out Transform t) ? t : null, hitboxLayer);
        }

        // Meshes: capsules throughout, a sphere head, boxes only where a box
        // is the right shape -- the feet and the visor. Sized a little inside
        // the hitboxes, so what you aim at is never smaller than what you see.
        //
        // The trunk was three CUBES until 2026-12-29. Chris: "get away from
        // the blocky look". A capsule scaled (width, length, depth) is an
        // elliptical cross-section with domed ends, which is a torso's shape
        // rather than a crate's, and it costs the same one primitive.
        //
        // The domes are the better half of this and are easy to miss: a box
        // segment ends flat at the bone, so the waist and the shoulders were
        // seams you could see. Capsule ends overlap into each other instead,
        // so the trunk reads as one piece.
        //
        // The hips segment is shorter than it is wide, so its capsule is
        // mostly dome -- which is a pelvis, and is why it is not a problem.
        //
        // The hitboxes are unaffected: they were fitted above, from the bone
        // POSITIONS, before any of this is hung on. Keeping the same widths
        // is what keeps the silhouette inside them.
        Limb(b["Hips"], b["Spine"], 0.32f, 0.2f, bodyMat, PrimitiveType.Capsule, -0.1f);
        Limb(b["Spine"], b["Chest"], 0.3f, 0.18f, bodyMat, PrimitiveType.Capsule);
        Limb(b["Chest"], b["Neck"], 0.36f, 0.21f, bodyMat, PrimitiveType.Capsule);
        Limb(b["Neck"], b["Head"], 0.08f, 0.08f, jointMat, PrimitiveType.Capsule);
        Ball(b["Head"], new Vector3(0f, 0.09f, 0f), 0.24f, bodyMat);
        // A visor, so which way the body is facing reads at a distance.
        Box(b["Head"], new Vector3(0f, 0.11f, 0.1f), new Vector3(0.18f, 0.06f, 0.06f), jointMat);

        foreach (string side in new[] { "Left", "Right" })
        {
            Limb(b[side + "UpperArm"], b[side + "LowerArm"], 0.11f, 0.11f, bodyMat, PrimitiveType.Capsule);
            Limb(b[side + "LowerArm"], b[side + "Hand"], 0.09f, 0.09f, bodyMat, PrimitiveType.Capsule);
            Ball(b[side + "Hand"], new Vector3(side == "Left" ? -0.07f : 0.07f, 0f, 0f), 0.1f, jointMat);
            Limb(b[side + "UpperLeg"], b[side + "LowerLeg"], 0.15f, 0.15f, bodyMat, PrimitiveType.Capsule);
            Limb(b[side + "LowerLeg"], b[side + "Foot"], 0.12f, 0.12f, bodyMat, PrimitiveType.Capsule);
            Box(b[side + "Foot"], new Vector3(0f, -0.04f, 0.06f), new Vector3(0.1f, 0.08f, 0.24f), jointMat);

            // Joints, at the bone origins, slightly wider than the limbs
            // either side of them.
            //
            // A capsule has domed ends, so two of them meeting at a straight
            // joint already look continuous -- it is the BENT joint that
            // gives the game away, where the two domes pull apart and leave a
            // notch on the outside of the elbow. A ball at the pivot fills
            // that at every angle, and it is the cheapest thing on this list
            // that makes a limb read as hinged rather than as snapped
            // together.
            //
            // In the joint material, which is already how the hands, feet and
            // neck are picked out, so this reads as the same body rather than
            // as decoration.
            Ball(b[side + "UpperArm"], Vector3.zero, 0.125f, jointMat);
            Ball(b[side + "LowerArm"], Vector3.zero, 0.105f, jointMat);
            Ball(b[side + "UpperLeg"], Vector3.zero, 0.17f, jointMat);
            Ball(b[side + "LowerLeg"], Vector3.zero, 0.145f, jointMat);
        }

        if (firstPerson)
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;

        Animator animator = model.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        PlaceholderPose pose = model.AddComponent<PlaceholderPose>();
        SerializedObject so = new SerializedObject(pose);
        so.FindProperty("hips").objectReferenceValue = b["Hips"];
        so.FindProperty("spine").objectReferenceValue = b["Spine"];
        so.FindProperty("chest").objectReferenceValue = b["Chest"];
        so.FindProperty("neck").objectReferenceValue = b["Neck"];
        so.FindProperty("leftUpperArm").objectReferenceValue = b["LeftUpperArm"];
        so.FindProperty("leftLowerArm").objectReferenceValue = b["LeftLowerArm"];
        so.FindProperty("rightUpperArm").objectReferenceValue = b["RightUpperArm"];
        so.FindProperty("rightLowerArm").objectReferenceValue = b["RightLowerArm"];
        so.FindProperty("leftUpperLeg").objectReferenceValue = b["LeftUpperLeg"];
        so.FindProperty("leftLowerLeg").objectReferenceValue = b["LeftLowerLeg"];
        so.FindProperty("rightUpperLeg").objectReferenceValue = b["RightUpperLeg"];
        so.FindProperty("rightLowerLeg").objectReferenceValue = b["RightLowerLeg"];
        // The feet, new on 2026-12-29. Without them the legs still swing and
        // the soles ride round with them, which is skating rather than
        // walking -- see PlaceholderPose.Leg, where the ankle undoes the
        // thigh and the knee to keep the sole near the floor.
        so.FindProperty("leftFoot").objectReferenceValue = b["LeftFoot"];
        so.FindProperty("rightFoot").objectReferenceValue = b["RightFoot"];
        so.ApplyModifiedPropertiesWithoutUndo();

        return model;
    }

    private static void Limb(Transform from, Transform to, float width, float depth, Material mat, PrimitiveType type, float startOffset = 0f)
    {
        Vector3 start = new Vector3(0f, startOffset, 0f);
        Vector3 end = from.InverseTransformPoint(to.position);
        Vector3 along = end - start;
        float length = along.magnitude;

        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Mesh";
        go.transform.SetParent(from, false);
        go.transform.localPosition = (start + end) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along);
        // A capsule primitive is 2 m tall, a cube 1 m.
        float lengthScale = type == PrimitiveType.Capsule ? length * 0.5f : length;
        go.transform.localScale = new Vector3(width, lengthScale, depth);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Ball(Transform bone, Vector3 local, float diameter, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Mesh";
        go.transform.SetParent(bone, false);
        go.transform.localPosition = local;
        go.transform.localScale = Vector3.one * diameter;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static void Box(Transform bone, Vector3 local, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Mesh";
        go.transform.SetParent(bone, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // --------------------------------------------------------------- katana

    /// A bone of a generated mannequin, by name. Deep, because the skeleton is
    /// a chain and the hand is five levels down.
    ///
    /// By name rather than by HumanBodyBones because the roles are only
    /// resolved while the skeleton is being built -- see MakeMannequin, which
    /// throws its lookup away once the hitboxes are fitted. The names are this
    /// builder's own (see Bones), so they are as stable as the roles are.
    public static Transform FindBone(GameObject model, string bone)
    {
        if (model == null)
            return null;

        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            if (t.name == bone)
                return t;

        return null;
    }

    /// A katana, in a fist.
    ///
    /// **It goes on the BODY's hand, not on the gun arm**, and that is the
    /// whole trick rather than an oversight. Holding this pulls the camera
    /// behind the shoulder -- that is what a melee weapon is for here -- and
    /// ViewPerspective switches off every renderer in the first-person view on
    /// its way out, so a katana built as a viewmodel would be hidden exactly
    /// when you are meant to be looking at it. On the bone it is animated by
    /// whatever is posing the arm, seen by everyone, and seen by you too.
    ///
    /// Blade along the bone's +y, which is up out of the fist. The mannequin's
    /// bones are identity-rotation, so +y is the world's up in the rest pose,
    /// and an arm hanging at the side then carries the sword upright rather
    /// than dragging its point along the floor -- which is what +x, straight
    /// out of the fist, would do. Worth checking by eye once there are real
    /// clips, because a clip can rotate the hand to anywhere.
    ///
    /// Built from three boxes like everything else here. No curve: that is a
    /// mesh, and the first question about a katana is whether it changes how
    /// the game plays, not whether its spine is right.
    public static Transform MakeKatana(Transform parent, Material blade, Material grip)
    {
        var root = new GameObject("Katana");
        root.transform.SetParent(parent, false);

        // The grip, in the fist. Long enough for two hands, which is what the
        // silhouette of this sword is.
        Box(root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.028f, 0.2f, 0.028f), grip);

        // The guard, which is the one feature that stops a long box reading as
        // a plank. Wide across, thin along the blade.
        Box(root.transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.1f, 0.016f, 0.038f), blade);

        // The blade. 0.72 m, so it is a sword against a 1.8 m body rather than
        // a greatsword or a knife.
        Box(root.transform, new Vector3(0f, 0.53f, 0f), new Vector3(0.026f, 0.72f, 0.013f), blade);

        return root.transform;
    }

    // --------------------------------------------------------- casting hand

    /// The off hand, for the first-person cast gesture. See ViewCastHand.
    ///
    /// Built from primitives like everything else here, and deliberately
    /// small: a palm, four fingers and a thumb, each finger hung off a
    /// knuckle transform so it can bend about its own base rather than about
    /// the middle of itself. That is the same trick the mannequin's limbs
    /// use, and it is the only reason a cube can be a finger.
    ///
    /// Two materials, not one. Chris, on the first version: "its so dark it
    /// doesnt really look like a hand". A single near-black material left a
    /// hand-shaped silhouette and nothing else, and the reference is a
    /// fingerless glove with bare fingers coming out of it -- that contrast
    /// is most of what says "hand" at this size. So the palm is the glove and
    /// the digits are skin.
    ///
    /// Returned knuckles-and-all, because the component has to rotate them
    /// and finding them by name afterwards would be a second place for the
    /// hierarchy to be written down.
    ///
    /// It is left ACTIVE here. ViewCastHand decides whether it rests on the
    /// weapon or out of sight -- but a hand that is inactive on the prefab is
    /// a hand nobody notices is broken, and this way it can be seen and
    /// positioned in the editor.
    ///
    /// `thumbOnPositiveX` mirrors it, and the thumb is the only thing it
    /// touches. It is named for the axis and not for a hand ON PURPOSE: which
    /// hand a thumb at +x looks like depends on which way ViewCastHand turns
    /// the wrist, and naming it "rightHand" got the flag flipped twice in one
    /// day. An axis is a fact about this method; a hand is not.
    public static Transform MakeCastHand(
        Transform parent, Material glove, Material skin, bool thumbOnPositiveX, out Transform[] knuckles)
    {
        var root = new GameObject("Cast Hand");
        root.transform.SetParent(parent, false);

        // The palm, in the glove. Thin, and a little longer than it is wide,
        // because the thing that says "hand" at this size is the proportion
        // rather than any detail.
        Box(root.transform, new Vector3(0f, 0f, 0.02f), new Vector3(0.085f, 0.028f, 0.1f), glove);

        // A back to the glove, a shade proud of the palm. It is what you are
        // looking at for most of the gesture and a flat slab reads as a
        // paddle; this gives the silhouette an edge to catch the light on.
        Box(root.transform, new Vector3(0f, 0.018f, 0.015f), new Vector3(0.075f, 0.012f, 0.08f), glove);

        // Four fingers across the front edge of the palm, each on its own
        // knuckle at the edge so it bends from there. The first segment keeps
        // the glove, the rest is skin, which is where a fingerless glove ends.
        float[] across = { -0.03f, -0.01f, 0.01f, 0.03f };
        float[] lengths = { 0.055f, 0.065f, 0.062f, 0.05f };

        // Fanned, not parallel. The reference is a hand thrown open and the
        // fingers splay apart as it opens; four parallel sticks read as a
        // comb however far they are spread. The yaw is about Y, which is the
        // palm's normal, so they fan within the plane of the palm.
        //
        // ViewCastHand composes its curl ON TOP of this rather than
        // overwriting it -- see Place, which keeps each knuckle's built
        // rotation. Writing a bare Euler there, as it used to, would throw
        // the fan away on the first frame.
        float[] fan = { -17f, -6f, 6f, 17f };

        var found = new Transform[across.Length];
        for (int i = 0; i < across.Length; i++)
        {
            var knuckle = new GameObject($"Knuckle {i + 1}");
            knuckle.transform.SetParent(root.transform, false);
            knuckle.transform.localPosition = new Vector3(across[i], 0f, 0.07f);
            knuckle.transform.localRotation = Quaternion.Euler(0f, fan[i], 0f);

            float stub = lengths[i] * 0.3f;
            Box(knuckle.transform, new Vector3(0f, 0f, stub * 0.5f),
                new Vector3(0.02f, 0.02f, stub), glove);

            // Half a length forward of the knuckle, so the cube's own centre
            // lands where the finger's middle should be.
            Box(knuckle.transform, new Vector3(0f, 0f, stub + (lengths[i] - stub) * 0.5f),
                new Vector3(0.018f, 0.018f, lengths[i] - stub), skin);

            found[i] = knuckle.transform;
        }

        // The thumb, off the side and angled out. Not a knuckle: it does not
        // curl with the others, it is what makes the splayed hand read as
        // open rather than as a paddle.
        //
        // **The thumb is the only part that says which hand this is**, which is
        // why it is the only part `rightHand` touches. Held palm toward you
        // with the fingers up, a right hand has its thumb on your left and a
        // left hand has it on your right -- so the sign of x, and of the yaw
        // that splays it, is the whole of the mirror. Everything else about a
        // hand this crude is symmetrical.
        //
        // **Both arenas pass true, and that is Chris's call over anatomy.**
        // Held palm-out with the fingers up, a thumb on the viewer's left is
        // a right hand; on the viewer's right it is a left hand. He has drawn
        // the gesture he wants twice, and both times the thumb is on the
        // left -- 2026-12-29: "his thumb is on the right side of the hand,
        // where it should be on the left and raised towards the camera like
        // its showing you the palm of their hand". He is the one looking at
        // it on a screen, so that is what gets built.
        //
        // It is still the OFF hand in every other respect: it comes up on
        // the left of the view and it leaves the grip while the right stays
        // on it, because the gun arm is the right arm. Only the thumb
        // disagrees, and if that ever reads wrong in motion it is this one
        // bool at the two call sites and nothing else.
        // It also comes OUT of the palm plane, toward whoever is looking at
        // the palm, rather than lying flat in it. Chris, 2026-12-29: the
        // thumb should be "raised towards the camera like its showing you the
        // palm of their hand". A thumb flat in the plane of the fingers is
        // the one thing that made the splayed hand read as a flat paddle --
        // a real thumb sits on the palm side and swings forward of it, and
        // that is most of what gives an open hand its depth. 28 degrees is
        // toward -y, which is the palm: the back of the glove is the slab at
        // +y above.
        float side = thumbOnPositiveX ? 1f : -1f;
        var thumb = new GameObject("Thumb");
        thumb.transform.SetParent(root.transform, false);
        thumb.transform.localPosition = new Vector3(0.045f * side, 0f, 0.015f);
        thumb.transform.localRotation = Quaternion.Euler(28f, -42f * side, 0f);
        Box(thumb.transform, new Vector3(0f, 0f, 0.012f), new Vector3(0.022f, 0.022f, 0.024f), glove);
        Box(thumb.transform, new Vector3(0f, 0f, 0.037f), new Vector3(0.02f, 0.02f, 0.026f), skin);

        // A forearm, running back from the wrist along -z. Chris, looking at
        // the original beside ours, 2026-12-29: "there is no way that could
        // be connected to a body ... what i would like is the third
        // screenshot which shows the arm comes up from the body". A hand
        // alone in the middle of the screen is a floating prop whichever way
        // round it is, and no amount of fixing the wrist was going to
        // address that.
        //
        // It runs off the bottom of the frame rather than ending in mid-air:
        // held up, the hand's local -z points down, and 0.25 m of arm from an
        // eye-level hand is past the bottom edge at this distance. An arm
        // that stopped where it could be seen to stop would be worse than no
        // arm, which is why it is this long rather than a stub.
        //
        // Glove cuff then bare forearm, the same split as the fingers, which
        // is what a fingerless glove with a wrist strap looks like.
        Box(root.transform, new Vector3(0f, 0f, -0.055f), new Vector3(0.072f, 0.05f, 0.05f), glove);
        Box(root.transform, new Vector3(0f, 0f, -0.165f), new Vector3(0.062f, 0.062f, 0.17f), skin);

        knuckles = found;
        return root.transform;
    }

    // ------------------------------------------------------------ animation

    private struct Slot
    {
        public string Name;
        public bool Loop;
        public Slot(string name, bool loop) { Name = name; Loop = loop; }
    }

    // Every clip the controller has a place for. Names say what goes in the
    // slot, not where it comes from: a Mixamo download and a Kinect capture
    // fill the same slot. docs/characters-and-animation.md lists the Mixamo
    // clip that fits each one.
    private static readonly Slot[] Slots =
    {
        new Slot("Stand_Idle", true),
        new Slot("Stand_WalkForward", true), new Slot("Stand_WalkBack", true),
        new Slot("Stand_WalkLeft", true), new Slot("Stand_WalkRight", true),
        new Slot("Stand_RunForward", true), new Slot("Stand_RunBack", true),
        new Slot("Stand_RunLeft", true), new Slot("Stand_RunRight", true),
        new Slot("Crouch_Idle", true),
        new Slot("Crouch_WalkForward", true), new Slot("Crouch_WalkBack", true),
        new Slot("Crouch_WalkLeft", true), new Slot("Crouch_WalkRight", true),
        new Slot("Prone_Idle", true),
        new Slot("Prone_CrawlForward", true), new Slot("Prone_CrawlBack", true),
        new Slot("Air_JumpUp", false), new Slot("Air_Fall", true),
        new Slot("Gesture_Magic", false), new Slot("Gesture_Tech", false),
    };

    /// The slots, for anything that needs to walk them without owning them.
    /// Exposed one field at a time rather than as the array, so that the list
    /// has exactly one definition and a reader cannot reorder it. ClipCheck
    /// reports against these.
    public static int SlotCount => Slots.Length;

    public static string SlotName(int index) => Slots[index].Name;

    /// Whether the slot wants Loop Time ticked on the clip in it.
    public static bool SlotLoops(int index) => Slots[index].Loop;

    // Blend positions, in m/s. These are THE CLIPS' OWN travel speeds, not
    // the speeds the body moves at, and that difference is the whole point.
    //
    // They used to be the body's: 2 and 5 standing, because PlayerMovement
    // moves at 5 m/s, 3 crouched at x0.6, 1.5 prone at x0.3. That is the
    // intuitive thing to file a clip under and it is wrong, because a blend
    // position is not a statement about the body. It is a promise about the
    // CLIP: "at this speed, play this one". Break the promise and the legs
    // cycle at one rate while the body covers ground at another, and the
    // feet skate -- which reads as the animation running ahead of the
    // movement and snapping back at every loop.
    //
    // Measured 2026-12-30 with Tools > UnityPB > Measure Clip Speeds, on the
    // Mixamo Action Adventure Pack:
    //
    //     walking                  1.60 m/s, filed at 2.00  (1.25x slide)
    //     running                  4.39 m/s, filed at 5.00  (1.14x slide)
    //     crouched sneaking left   0.98 m/s, filed at 3.00  (3.06x slide)
    //     crouched sneaking right  1.11 m/s, filed at 3.00  (2.70x slide)
    //
    // Re-measure after changing a clip. These are facts about the files in
    // the project, so they go stale when the files do, which is why there is
    // a tool rather than a comment telling somebody to count frames.
    //
    // **These four are the FORWARD clip's speed, and the other three
    // directions no longer have to match it.** One ring radius was fine
    // while every direction held the same forward clip and became wrong the
    // moment they did not: Chris's eight Stand clips measure 1.60, 1.77,
    // 1.27, 0.40, 4.39, 4.34, 4.45 and 1.73, so no single number is right
    // for more than one of them. Each child of the tree now carries its own
    // playback rate instead -- see StrideFor -- which is what lets a 0.40
    // m/s strafe and a 1.60 m/s walk sit on the same ring without either
    // sliding.
    public const float WalkSpeed = 1.6f;
    public const float RunSpeed = 4.4f;
    public const float CrouchSpeed = 1f;
    public const float CrawlSpeed = 1f;

    // Measured clip speeds by slot, and what was in the slot when they were
    // measured. Written by Tools > UnityPB > Measure Clip Speeds; read here.
    // Empty until that has been run, which is a build with no corrections
    // rather than a broken one.
    private static Dictionary<string, (string id, float speed)> speeds =
        new Dictionary<string, (string, float)>();

    // Slot -> the identity of the clip actually in it right now, so a
    // measurement taken for a clip that has since been replaced is ignored
    // instead of applied to its successor.
    private static Dictionary<string, string> inSlot = new Dictionary<string, string>();

    // Why a slot got no correction, collected while the tree is built and
    // reported once. A silent 1.0 is how the crouch-speed bug lasted a
    // fortnight.
    private static readonly List<string> strideNotes = new List<string>();

    public const string SpeedsPath = AnimDir + "/CharacterClips.speeds.txt";

    /// Where the measurements for one set of clips live: beside the set, and
    /// named after it.
    ///
    /// **A variant needs its own file because it needs its own TREE.** The
    /// rate a blend tree child plays at is stored in the AnimatorController,
    /// not in the override set that wraps it -- so two sets sharing one
    /// controller necessarily play every clip at the same rate, whatever
    /// clips are in them. The sword walk travels 0.96 m/s against the base
    /// walk's 1.60, so sharing the base's rates would leave a swordsman's
    /// legs cycling at 60% of the ground he covers. Hence a controller per
    /// set, and a measurement file per controller.
    public static string SpeedsPathFor(string overridePath) =>
        System.IO.Path.ChangeExtension(overridePath, null) + ".speeds.txt";

    /// The sword set's own tree. Same states, same transitions, same
    /// parameters as the base -- only the per-child playback rates differ,
    /// which is the whole reason it is a second asset.
    public const string SwordControllerPath = AnimDir + "/Character_Sword.controller";

    /// The locomotion set worn while a great sword is out. Generated from
    /// the base set; see MakeVariant.
    public const string SwordOverridePath =
        AnimDir + "/CharacterClips_Sword.overrideController";

    public static AnimatorOverrideController LoadSwordClips() =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(SwordOverridePath);

    /// A clip's identity: its file and its id within that file. Shared with
    /// ClipSpeeds, which writes it, so the two cannot drift into different
    /// spellings of the same clip.
    public static string ClipIdentity(AnimationClip clip)
    {
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                   clip, out string guid, out long local)
            ? guid + ":" + local
            : clip.name;
    }

    /// How fast this slot's clip must be played to cover its blend position.
    ///
    /// A blend position is a promise -- "at this speed, play this one" -- and
    /// the clip either keeps it or does not. Where it does not, the rate
    /// makes up the difference: ring 1.6 m/s over a clip that travels 0.40
    /// is 4x, and the legs cycle four times over while the body covers the
    /// ground once. Wrong-looking, and far less wrong than skating.
    ///
    /// 1.0 wherever the answer is not known, and every such slot is named in
    /// the report rather than passed over.
    private static float StrideFor(string slot, float ring)
    {
        // The idle at the centre of the tree. Nothing travels, so there is
        // nothing to keep up with.
        if (ring <= 0.01f)
            return 1f;

        if (!inSlot.TryGetValue(slot, out string holding))
            return 1f;  // Empty slot. It has its own warning already.

        if (!speeds.TryGetValue(slot, out (string id, float speed) m))
        {
            strideNotes.Add($"{slot}: never measured");
            return 1f;
        }

        if (m.id != holding)
        {
            strideNotes.Add($"{slot}: holds a different clip than was measured");
            return 1f;
        }

        if (m.speed <= 0.01f)
        {
            strideNotes.Add($"{slot}: measured In Place, no speed to match");
            return 1f;
        }

        return ring / m.speed;
    }

    /// The measurement file, as slot -> (clip identity, metres per second).
    private static Dictionary<string, (string, float)> LoadSpeeds(string path)
    {
        Dictionary<string, (string, float)> found =
            new Dictionary<string, (string, float)>();

        if (!System.IO.File.Exists(path))
            return found;

        foreach (string line in System.IO.File.ReadAllLines(path))
        {
            string text = line.Trim();
            if (text.Length == 0 || text.StartsWith("#"))
                continue;

            string[] parts = text.Split('\t');
            if (parts.Length < 3
                || !float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                       System.Globalization.CultureInfo.InvariantCulture, out float speed))
                continue;

            found[parts[0]] = (parts[1], speed);
        }

        return found;
    }

    /// The controller, the mask, the stand-in clips and the override
    /// controller. Returns the override controller, which is what the bodies
    /// use, so that whatever has been dropped into it plays.
    public static AnimatorOverrideController MakeAnimation()
    {
        EnsureFolder(AnimDir);
        EnsureFolder(SlotDir);

        Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        foreach (Slot slot in Slots)
            clips[slot.Name] = StandInClip(slot);

        // Read what is assigned before the controller it hangs off is
        // replaced: an override controller with no controller reports no
        // overrides at all.
        AnimatorOverrideController overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);
        List<KeyValuePair<AnimationClip, AnimationClip>> assigned = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        if (overrides != null && overrides.runtimeAnimatorController != null)
            overrides.GetOverrides(assigned);

        // The VARIANT has to be read here too, beside the base, and not down
        // in MakeSwordVariant where it belongs by subject.
        //
        // MakeController deletes the controller it is about to write. Every
        // override set hanging off it -- the base and every variant -- then
        // holds a reference to a destroyed object, and an override controller
        // with no controller reports NO OVERRIDES AT ALL. Read a variant after
        // that point and it looks empty, so every slot falls back to the base
        // and the variant's own clips are silently deleted.
        //
        // That is not hypothetical: it ate the two sword clips on the first
        // rebuild after the variant grew a tree of its own. The base had this
        // right from the start, three lines above; I put the variant's copy of
        // the same read in the wrong place.
        Dictionary<string, AnimationClip> baseline = Assignments(assigned);
        Dictionary<string, AnimationClip> swordOwn = VariantOwn(SwordOverridePath, baseline);

        // What is in each slot now, and what each slot's clip was measured
        // at. Both are read before the tree is built, because the tree is
        // where the two meet.
        inSlot.Clear();
        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in assigned)
            if (pair.Key != null && pair.Value != null && !pair.Value.empty)
                inSlot[pair.Key.name] = ClipIdentity(pair.Value);

        speeds = LoadSpeeds(SpeedsPath);
        strideNotes.Clear();

        AvatarMask mask = MakeUpperBodyMask();
        AnimatorController controller = MakeController(clips, mask, ControllerPath);
        ReportStrides("the base set");

        if (overrides == null)
        {
            overrides = new AnimatorOverrideController(controller) { name = "CharacterClips" };
            AssetDatabase.CreateAsset(overrides, OverridePath);
        }
        else
        {
            overrides.runtimeAnimatorController = controller;
            if (assigned.Count > 0)
                overrides.ApplyOverrides(assigned);
            EditorUtility.SetDirty(overrides);
        }

        int filled = 0;
        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in assigned)
            if (pair.Value != null)
                filled++;
        Debug.Log(filled == 0
            ? $"CharacterBuilder: no clips assigned yet, so bodies use the placeholder pose. Drop clips into {OverridePath} to animate them."
            : $"CharacterBuilder: kept {filled} assigned clip(s) in {OverridePath}.");

        MakeSwordVariant(clips, mask, baseline, swordOwn);

        return overrides;
    }

    /// The sword set, its own tree, and the rates that tree plays at.
    ///
    /// **Three steps, and the order of them is the whole point.** What the
    /// variant holds has to be read BEFORE its controller is replaced, the
    /// rates have to be known BEFORE its tree is built, and the tree has to
    /// exist before the set can be pointed at it. Read, build, write.
    private static void MakeSwordVariant(
        Dictionary<string, AnimationClip> clips,
        AvatarMask mask,
        Dictionary<string, AnimationClip> baseline,
        Dictionary<string, AnimationClip> own)
    {
        // What this set has in each slot: the base everywhere it was copied,
        // its own clip everywhere it was not. The rates are computed from
        // THIS, which is the difference between a swordsman whose legs keep
        // up and one whose legs are the base set's.
        inSlot.Clear();
        foreach (KeyValuePair<string, AnimationClip> pair in baseline)
            inSlot[pair.Key] = ClipIdentity(pair.Value);
        foreach (KeyValuePair<string, AnimationClip> pair in own)
            inSlot[pair.Key] = ClipIdentity(pair.Value);

        speeds = LoadSpeeds(SpeedsPathFor(SwordOverridePath));
        strideNotes.Clear();

        AnimatorController tree = MakeController(clips, mask, SwordControllerPath);
        ReportStrides("CharacterClips_Sword");

        MakeVariant(tree, baseline, own, SwordOverridePath, "CharacterClips_Sword");
    }

    /// Which slots a variant filled for itself, as against which it merely
    /// inherited from the base.
    ///
    /// Read before the controller underneath is swapped: an override
    /// controller with no controller reports no overrides at all.
    private static Dictionary<string, AnimationClip> VariantOwn(
        string path, Dictionary<string, AnimationClip> baseline)
    {
        Dictionary<string, AnimationClip> own = new Dictionary<string, AnimationClip>();

        AnimatorOverrideController variant =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        if (variant == null || variant.runtimeAnimatorController == null)
            return own;

        List<KeyValuePair<AnimationClip, AnimationClip>> had =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        variant.GetOverrides(had);

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in had)
        {
            if (pair.Key == null || pair.Value == null || pair.Value.empty)
                continue;

            baseline.TryGetValue(pair.Key.name, out AnimationClip fromBase);
            if (pair.Value != fromBase)
                own[pair.Key.name] = pair.Value;
        }

        return own;
    }

    /// Says which slots of the set just built play at their clip's own pace
    /// rather than the pace their blend position promises. Named, because a
    /// silent 1.0 is how the crouch-speed bug lasted a fortnight -- and the
    /// set is named too, since there are two of them now and "Stand_WalkForward
    /// was never measured" means different work depending on which.
    private static void ReportStrides(string label)
    {
        if (strideNotes.Count == 0)
            return;

        Debug.LogWarning(
            $"CharacterBuilder: in {label}, {strideNotes.Count} locomotion slot(s) play at "
            + "their clip's own pace rather than the pace their blend position promises, so the "
            + "feet will slide there by however far apart the two are. Run Tools > UnityPB > "
            + "Measure Clip Speeds and rebuild.\n  " + string.Join("\n  ", strideNotes));
    }

    /// A second set of clips for a weapon that stands differently.
    ///
    /// Chris chose this over two other answers and the reasoning is worth
    /// keeping. Overwriting the shared set was free and would have put a
    /// sword stance on the body while it held a gun. An upper-body layer
    /// masked per weapon is how most shooters do it and is probably where
    /// this ends up -- but it assumes the difference between a sword run and
    /// a gun run is ARMS, and a great sword is a whole-body stance: the legs
    /// are wider and the lean is different. A masked layer cannot say that.
    ///
    /// **The variant is generated FROM the base, so filling the base fills
    /// this too.** Every slot Chris has already filled stays filled here, and
    /// a sword clip replaces exactly the one slot it is for. Two clips in and
    /// the sword body runs and walks as a swordsman and does everything else
    /// as itself.
    ///
    /// **Which slots are the variant's own is derived, not remembered.** A
    /// slot holding the same clip as the base was copied here by this method
    /// and must follow the base when the base changes; a slot holding
    /// something else was put there by hand and must survive. No record file,
    /// no flag, and the one case it gets wrong -- deliberately assigning the
    /// base's own clip to a variant slot -- leaves that slot holding exactly
    /// what was asked for anyway.
    private static AnimatorOverrideController MakeVariant(
        AnimatorController controller,
        Dictionary<string, AnimationClip> baseline,
        Dictionary<string, AnimationClip> own,
        string path,
        string label)
    {
        AnimatorOverrideController variant =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);

        if (variant == null)
        {
            variant = new AnimatorOverrideController(controller) { name = label };
            AssetDatabase.CreateAsset(variant, path);
        }
        else
        {
            variant.runtimeAnimatorController = controller;
        }

        List<KeyValuePair<AnimationClip, AnimationClip>> apply =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        variant.GetOverrides(apply);

        for (int i = 0; i < apply.Count; i++)
        {
            AnimationClip key = apply[i].Key;
            if (key == null)
                continue;

            AnimationClip clip =
                own.TryGetValue(key.name, out AnimationClip mine) ? mine
                : baseline.TryGetValue(key.name, out AnimationClip shared) ? shared
                : null;

            apply[i] = new KeyValuePair<AnimationClip, AnimationClip>(key, clip);
        }

        variant.ApplyOverrides(apply);
        EditorUtility.SetDirty(variant);

        Debug.Log(own.Count == 0
            ? $"CharacterBuilder: {label} is a copy of the base set. Drop a clip into it to "
                + "give this weapon a stance of its own; everything left alone follows the base."
            : $"CharacterBuilder: {label} has {own.Count} clip(s) of its own: "
                + string.Join(", ", own.Keys) + ". The rest follow the base set.");

        return variant;
    }

    /// Slot name -> the clip in it, skipping the empty stand-ins.
    private static Dictionary<string, AnimationClip> Assignments(
        List<KeyValuePair<AnimationClip, AnimationClip>> pairs)
    {
        Dictionary<string, AnimationClip> map = new Dictionary<string, AnimationClip>();
        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
            if (pair.Key != null && pair.Value != null && !pair.Value.empty)
                map[pair.Key.name] = pair.Value;

        return map;
    }

    private static AnimationClip StandInClip(Slot slot)
    {
        string path = $"{SlotDir}/{slot.Name}.anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null)
            return clip;

        clip = new AnimationClip { name = slot.Name };
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = slot.Loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static AvatarMask MakeUpperBodyMask()
    {
        AvatarMask mask = new AvatarMask { name = "UpperBody" };
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            AvatarMaskBodyPart part = (AvatarMaskBodyPart)i;
            bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head
                || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers
                || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(part, upper);
        }

        AssetDatabase.DeleteAsset(MaskPath);
        AssetDatabase.CreateAsset(mask, MaskPath);
        return mask;
    }

    private static AnimatorController MakeController(
        Dictionary<string, AnimationClip> c, AvatarMask mask, string path)
    {
        AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Stance", AnimatorControllerParameterType.Int);
        controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
        controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("LookPitch", AnimatorControllerParameterType.Float);
        controller.AddParameter("Gesture", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("GestureKind", AnimatorControllerParameterType.Int);

        // Stride scales how fast a locomotion state plays. The blend tree
        // decides WHICH clip at a given speed; this covers the speeds the
        // tree cannot reach, because the fastest clip is slower than the
        // body. Running travels 4.4 m/s and the body does 5, so the run node
        // is the end of the tree and everything past it would slide. Crouch
        // is the bad case: a 1 m/s sneak against a 3 m/s crouch walk is most
        // of that stance spent off the end of its own tree.
        //
        // It is 1 inside the range the clips cover, so it does nothing at
        // all where the blend positions are already honest.
        controller.AddParameter("Stride", AnimatorControllerParameterType.Float);

        // ---- Base layer: one state per stance, plus the air.
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        AnimatorState stand = Directional(controller, sm, "Stand", new[]
        {
            (c["Stand_Idle"], Vector2.zero),
            (c["Stand_WalkForward"], new Vector2(0f, WalkSpeed)),
            (c["Stand_WalkBack"], new Vector2(0f, -WalkSpeed)),
            (c["Stand_WalkLeft"], new Vector2(-WalkSpeed, 0f)),
            (c["Stand_WalkRight"], new Vector2(WalkSpeed, 0f)),
            (c["Stand_RunForward"], new Vector2(0f, RunSpeed)),
            (c["Stand_RunBack"], new Vector2(0f, -RunSpeed)),
            (c["Stand_RunLeft"], new Vector2(-RunSpeed, 0f)),
            (c["Stand_RunRight"], new Vector2(RunSpeed, 0f)),
        });
        AnimatorState crouch = Directional(controller, sm, "Crouch", new[]
        {
            (c["Crouch_Idle"], Vector2.zero),
            (c["Crouch_WalkForward"], new Vector2(0f, CrouchSpeed)),
            (c["Crouch_WalkBack"], new Vector2(0f, -CrouchSpeed)),
            (c["Crouch_WalkLeft"], new Vector2(-CrouchSpeed, 0f)),
            (c["Crouch_WalkRight"], new Vector2(CrouchSpeed, 0f)),
        });
        AnimatorState prone = Directional(controller, sm, "Prone", new[]
        {
            (c["Prone_Idle"], Vector2.zero),
            (c["Prone_CrawlForward"], new Vector2(0f, CrawlSpeed)),
            (c["Prone_CrawlBack"], new Vector2(0f, -CrawlSpeed)),
        });

        BlendTree airTree = Tree(controller, "Air", BlendTreeType.Simple1D, "VerticalSpeed", null);
        airTree.AddChild(c["Air_Fall"], -4f);
        airTree.AddChild(c["Air_JumpUp"], 4f);
        AnimatorState air = sm.AddState("Air");
        air.motion = airTree;

        // Only the locomotion states, never Air and never the gestures. A
        // jump that played faster because you happened to be moving faster
        // would be a different jump at every speed, and a cast's length is
        // the ability's to decide.
        foreach (AnimatorState state in new[] { stand, crouch, prone })
        {
            state.speedParameterActive = true;
            state.speedParameter = "Stride";
        }

        sm.defaultState = stand;

        // Any State transitions, so a stance change or a fall cuts straight
        // across from wherever the body is. Grounded-ness is the debounced
        // Airborne, not isGrounded, which flickers on ramps.
        Ground(sm, stand, 0);
        Ground(sm, crouch, 1);
        Ground(sm, prone, 2);
        AnimatorStateTransition toAir = sm.AddAnyStateTransition(air);
        toAir.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
        Quick(toAir);

        // ---- Gesture layer: upper body only, over the top of locomotion.
        // Empty unless a cast is playing, so the legs keep walking while the
        // arms cast. This is where Kinect captures fit first: a cast is a
        // short upper-body move, which is what a depth camera records well.
        controller.AddLayer("Gesture");
        AnimatorControllerLayer[] layers = controller.layers;
        layers[1].defaultWeight = 1f;
        layers[1].avatarMask = mask;
        layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;

        AnimatorStateMachine gsm = controller.layers[1].stateMachine;
        AnimatorState empty = gsm.AddState("Empty");
        gsm.defaultState = empty;
        GestureState(gsm, empty, "Magic", c["Gesture_Magic"], 0);
        GestureState(gsm, empty, "Tech", c["Gesture_Tech"], 1);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorState Directional(AnimatorController controller, AnimatorStateMachine sm, string name, (AnimationClip clip, Vector2 at)[] children)
    {
        BlendTree tree = Tree(controller, name, BlendTreeType.FreeformDirectional2D, "MoveX", "MoveZ");
        foreach ((AnimationClip clip, Vector2 at) in children)
            tree.AddChild(clip, at);

        // Each child plays at whatever rate covers its own blend position.
        // The stand-in is named for its slot, which is why clip.name is the
        // slot here -- the real clip is swapped in by the override at run
        // time and the tree never sees it.
        //
        // ChildMotion is a struct, so this reads the array out, changes it,
        // and puts it back. Writing through tree.children[i] compiles and
        // changes a copy.
        ChildMotion[] built = tree.children;
        for (int i = 0; i < built.Length && i < children.Length; i++)
            built[i].timeScale = StrideFor(children[i].clip.name, children[i].at.magnitude);
        tree.children = built;

        AnimatorState state = sm.AddState(name);
        state.motion = tree;
        return state;
    }

    private static BlendTree Tree(AnimatorController controller, string name, BlendTreeType type, string x, string y)
    {
        BlendTree tree = new BlendTree
        {
            name = name,
            blendType = type,
            blendParameter = x,
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy,
        };
        if (y != null)
            tree.blendParameterY = y;
        AssetDatabase.AddObjectToAsset(tree, controller);
        return tree;
    }

    private static void Ground(AnimatorStateMachine sm, AnimatorState state, int stance)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(state);
        t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Airborne");
        t.AddCondition(AnimatorConditionMode.Equals, stance, "Stance");
        Quick(t);
    }

    private static void Quick(AnimatorStateTransition t)
    {
        t.canTransitionToSelf = false;
        t.hasExitTime = false;
        t.duration = 0.15f;
    }

    private static void GestureState(AnimatorStateMachine gsm, AnimatorState empty, string name, AnimationClip clip, int kind)
    {
        AnimatorState state = gsm.AddState(name);
        state.motion = clip;

        AnimatorStateTransition enter = gsm.AddAnyStateTransition(state);
        enter.AddCondition(AnimatorConditionMode.If, 0f, "Gesture");
        enter.AddCondition(AnimatorConditionMode.Equals, kind, "GestureKind");
        enter.hasExitTime = false;
        enter.duration = 0.1f;
        enter.canTransitionToSelf = true;

        AnimatorStateTransition leave = state.AddTransition(empty);
        leave.hasExitTime = true;
        leave.exitTime = 0.85f;
        leave.duration = 0.15f;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
