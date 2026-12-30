using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/*
 * Sets the import settings that every animation file in this project needs,
 * on all of them at once.
 *
 * Tools > UnityPB > Fix Animation Import Settings.
 *
 * ClipCheck reports the 84 tick boxes that fail silently. This is the other
 * half: it sets the ones whose right value is a fact about this project
 * rather than a decision about a clip, so the only thing left to do by hand
 * is decide which clip belongs in which slot.
 *
 * Two of the four are never a judgement call:
 *
 *  - **Humanoid rig.** A Generic clip does not retarget at all. It is not
 *    that it retargets badly -- Unity has no Avatar to map it through, so
 *    the clip simply cannot play on another skeleton, and nothing says so.
 *    A freshly imported FBX defaults to Generic, so this is wrong on every
 *    file until somebody changes it.
 *  - **Bake Into Pose, all three root channels.** This project drives the
 *    body's position itself, in PlayerMovement and in NetPlayer, and the
 *    Animator must contribute nothing. A clip with root motion left in
 *    walks the body away from its own collider a few centimetres at a time,
 *    and offline the hitboxes ride the bones, so the thing you shoot at
 *    drifts away from the thing you see. Also silent.
 *
 * Loop Time is the one that IS a judgement call, because it depends on which
 * slot the clip ends up in -- CharacterBuilder.SlotLoops is the answer and it
 * is keyed by slot, not by clip. So this reads the override controller: a
 * clip already sitting in a slot gets that slot's answer, and one that is not
 * assigned yet is listed and left alone. Which means the useful order is:
 *
 *      run this -> assign clips to slots -> run this again -> ClipCheck
 *
 * The second run is what sets Loop Time, and ClipCheck is what confirms it.
 *
 * It does NOT assign clips to slots, and that is deliberate -- the same line
 * ClipCheck draws. Which clip is "the walk" is a decision about how the game
 * should look, and a tool that guessed from filenames would be wrong quietly,
 * which is the exact failure mode all of this exists to remove.
 */
public static class ClipImport
{
    private const string OverridePath =
        "Assets/_Project/Animation/CharacterClips.overrideController";

    /// Every set a clip can be filed in. A variant's slots are slots.
    private static readonly string[] SetPaths =
    {
        OverridePath,
        CharacterBuilder.SwordOverridePath,
    };

    // Where model files live. Anything outside these is left alone: the
    // Fusion and Simple KCC packages ship their own, and setting a Humanoid
    // rig on somebody else's sample is not this tool's business.
    private static readonly string[] SearchFolders =
    {
        "Assets/_Project/Animation",
        "Assets/_Project/Characters",
    };

    [MenuItem("Tools/UnityPB/Fix Animation Import Settings")]
    public static void Fix()
    {
        List<string> paths = ModelPaths();
        if (paths.Count == 0)
        {
            Debug.LogWarning(
                "ClipImport: no model files found under " +
                string.Join(" or ", SearchFolders) + ". Nothing to do.");
            return;
        }

        // Slot name by clip, so a clip that is already in a slot can be given
        // that slot's Loop Time. Built once rather than per clip.
        Dictionary<string, bool> loopByClip = LoopFlagsFromSlots(out int assigned);

        StringBuilder report = new StringBuilder();
        report.AppendLine($"ClipImport: {paths.Count} model files under " +
            string.Join(" and ", SearchFolders) + ".");
        report.AppendLine();

        int changed = 0;
        int loopUnknown = 0;

        // Deliberately NOT wrapped in StartAssetEditing/StopAssetEditing.
        // Batching defers every import to the end of the block, and FixOne
        // depends on a reimport landing in the middle of its own work: it
        // sets the rig, reimports, and only then reads the clip list, because
        // the take names and defaults come out of the import. Under batching
        // that read would still see the Generic import and the per-clip
        // settings would be written against the wrong list. Slower, and the
        // only version that is correct.
        try
        {
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                EditorUtility.DisplayProgressBar(
                    "Fixing animation import settings",
                    System.IO.Path.GetFileName(path),
                    (float)i / paths.Count);

                List<string> did = FixOne(path, loopByClip, ref loopUnknown);
                if (did.Count > 0)
                {
                    changed++;
                    report.AppendLine($"  {System.IO.Path.GetFileName(path)}");
                    foreach (string line in did)
                        report.AppendLine($"      {line}");
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        report.AppendLine();
        if (changed == 0)
            report.AppendLine("Nothing needed changing. Every file was already set.");
        else
            report.AppendLine($"{changed} of {paths.Count} files changed.");

        if (assigned == 0)
        {
            report.AppendLine();
            report.AppendLine(
                "No clip is in a slot yet, so Loop Time was left alone on all of " +
                "them -- it is a fact about the slot, not about the clip. Assign " +
                "clips to CharacterClips.overrideController, run this again to set " +
                "Loop Time, then Tools > UnityPB > Check Animation Clips.");
        }
        else if (loopUnknown > 0)
        {
            report.AppendLine();
            report.AppendLine(
                $"{loopUnknown} clips are not in any slot, so their Loop Time was " +
                "left alone. That is not a fault: a clip nothing uses needs no " +
                "setting. Run this again after assigning more.");
        }

        Debug.Log(report.ToString());
    }

    /// Every model file under the search folders.
    private static List<string> ModelPaths()
    {
        List<string> paths = new List<string>();
        List<string> folders = new List<string>();
        foreach (string folder in SearchFolders)
            if (AssetDatabase.IsValidFolder(folder))
                folders.Add(folder);

        if (folders.Count == 0)
            return paths;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", folders.ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(path) && !paths.Contains(path))
                paths.Add(path);
        }

        paths.Sort();
        return paths;
    }

    /// The key for one clip: its file and its name together.
    ///
    /// The name alone is NOT unique, and assuming it was is a bug this file
    /// shipped with for one commit. Every Mixamo FBX names its take
    /// "mixamo.com", so all 23 clips in a pack share one name -- and a
    /// dictionary keyed on that would have given Air_JumpUp, which must not
    /// loop, the Loop Time of whichever other clip was looked up first.
    /// Within one file a clip name IS unique, so the file plus the name is.
    private static string Key(string path, string clipName) => path + "|" + clipName;

    /// Whether each clip currently in a slot should loop, keyed by Key().
    private static Dictionary<string, bool> LoopFlagsFromSlots(out int assigned)
    {
        assigned = 0;
        Dictionary<string, bool> loops = new Dictionary<string, bool>();

        // Slot name -> should it loop. The override controller keys its slots
        // by the empty stand-in clips, so the key's name is the slot's name,
        // exactly as ClipCheck reads it.
        Dictionary<string, bool> slotLoops = new Dictionary<string, bool>();
        for (int i = 0; i < CharacterBuilder.SlotCount; i++)
            slotLoops[CharacterBuilder.SlotName(i)] = CharacterBuilder.SlotLoops(i);

        // EVERY set, not just the base one. A clip that lives only in a
        // weapon's variant is in a slot all the same, and reading the base
        // alone left the sword walk and the sword run with Loop Time off --
        // a walk that plays once and holds its last frame, which is most of
        // what "the walk doesn't feel right" was.
        List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();

        foreach (string path in SetPaths)
        {
            AnimatorOverrideController overrides =
                AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (overrides == null || overrides.runtimeAnimatorController == null)
                continue;

            List<KeyValuePair<AnimationClip, AnimationClip>> set =
                new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(set);
            pairs.AddRange(set);
        }

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
        {
            if (pair.Key == null || pair.Value == null || pair.Value.empty)
                continue;

            if (!slotLoops.TryGetValue(pair.Key.name, out bool shouldLoop))
                continue;

            assigned++;

            // The SAME clip in two slots that disagree about looping is a
            // real conflict. Looping wins, because a loop played once reads
            // as a pause and a one-shot played on a loop reads as a stutter
            // -- the first is survivable and the second is not. Note this is
            // now genuinely about one clip, not about two clips that happen
            // to share the name "mixamo.com".
            string key = Key(AssetDatabase.GetAssetPath(pair.Value), pair.Value.name);
            if (loops.TryGetValue(key, out bool already))
                loops[key] = already || shouldLoop;
            else
                loops[key] = shouldLoop;
        }

        return loops;
    }

    /// Sets what one file needs. Returns a line per thing changed, so the
    /// report says what happened rather than only that something did.
    private static List<string> FixOne(
        string path, Dictionary<string, bool> loopByClip, ref int loopUnknown)
    {
        List<string> did = new List<string>();

        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            return did;

        bool rigChanged = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            did.Add($"rig {importer.animationType} -> Humanoid");
            importer.animationType = ModelImporterAnimationType.Human;
            rigChanged = true;
        }

        // Only meaningful on a Humanoid rig, and only when this file is the
        // one defining the Avatar. A file set to copy somebody else's Avatar
        // is left as it is: that is a deliberate arrangement, not a mistake.
        if (importer.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
        {
            did.Add("Avatar Definition None -> Create From This Model");
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            rigChanged = true;
        }

        // The rig has to be reimported before the clip list can be trusted:
        // the take names and the defaults come out of the import, so reading
        // them from a file that is still Generic reads the wrong thing.
        if (rigChanged)
            importer.SaveAndReimport();

        importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
            return did;

        // clipAnimations is empty until something writes to it, and the
        // inspector shows defaultClipAnimations in the meantime. Writing the
        // defaults back is what turns "whatever Unity decided" into settings
        // this project owns.
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        if (clips == null || clips.Length == 0)
            return did;

        bool clipsChanged = false;

        foreach (ModelImporterClipAnimation clip in clips)
        {
            List<string> onThis = new List<string>();

            if (!clip.lockRootRotation)
            {
                clip.lockRootRotation = true;
                onThis.Add("rotation");
            }

            if (!clip.lockRootHeightY)
            {
                clip.lockRootHeightY = true;
                onThis.Add("Y");
            }

            if (onThis.Count > 0)
            {
                did.Add($"{clip.name}: baked into pose -- {string.Join(", ", onThis)}");
                clipsChanged = true;
            }

            // And Position XZ is the one that must NOT be baked, which is the
            // asymmetry to understand before touching any of these again.
            //
            // Rotation and height are SHAPES of the pose: a prone clip is a
            // body lying down and a crouch is a body held low, and baking
            // keeps that shape when the root is left alone. Horizontal travel
            // is not a shape, it is DISPLACEMENT -- and displacement is the
            // controller's, not the clip's.
            //
            // Baked, the travel stays in the bones while the GameObject stands
            // still, so the body walks away from its own collider and snaps
            // back at every loop: the mesh goes through a wall the player is
            // standing against. Unbaked, the travel is extracted as root
            // motion, and Apply Root Motion is off on every body here, so it
            // is discarded and the clip plays in place -- which is what the
            // blend tree and the per-child rates are built on top of.
            //
            // The docs in this repo said to bake all three, and that was
            // written from memory before a single clip existed. Chris found
            // it the day the katana put a camera behind the body: in first
            // person you cannot see your own drift.
            if (clip.lockRootPositionXZ)
            {
                clip.lockRootPositionXZ = false;
                did.Add($"{clip.name}: XZ travel UNBAKED -- it was walking the body off its collider");
                clipsChanged = true;
            }

            // Based Upon, which is the dropdown beside each tick box. Original
            // for rotation and Feet for Y, per characters-and-animation.md:
            // Feet is what keeps a body's soles on the floor rather than its
            // centre of mass at a fixed height, which is the difference
            // between a crouch that stands on the ground and one that sinks.
            if (!clip.keepOriginalOrientation)
            {
                clip.keepOriginalOrientation = true;
                did.Add($"{clip.name}: rotation Based Upon -> Original");
                clipsChanged = true;
            }

            if (!clip.heightFromFeet)
            {
                clip.heightFromFeet = true;
                did.Add($"{clip.name}: Y Based Upon -> Feet");
                clipsChanged = true;
            }

            // Looked up before any rename below, because that is the name
            // the override controller is holding right now.
            if (loopByClip.TryGetValue(Key(path, clip.name), out bool shouldLoop))
            {
                if (clip.loopTime != shouldLoop)
                {
                    clip.loopTime = shouldLoop;
                    did.Add($"{clip.name}: Loop Time -> {(shouldLoop ? "on" : "off")}, from its slot");
                    clipsChanged = true;
                }
            }
            else
            {
                loopUnknown++;
            }

            // Name the clip after its file. Every Mixamo download calls its
            // take "mixamo.com", so without this the override controller is
            // 21 rows of identical names and there is no way to tell which
            // clip you are dragging -- which is a real obstacle to the one
            // job this tool deliberately leaves to a human.
            //
            // Only when the file holds exactly one clip, which every Mixamo
            // download does. More than one and the file name cannot name them
            // all, so they are left alone rather than numbered arbitrarily.
            //
            // Safe for clips already in a slot: the override controller
            // references a sub-asset by fileID, not by name, so renaming does
            // not orphan an assignment.
            if (clips.Length == 1)
            {
                string wanted = System.IO.Path.GetFileNameWithoutExtension(path);
                if (clip.name != wanted)
                {
                    did.Add($"renamed clip \"{clip.name}\" -> \"{wanted}\"");
                    clip.name = wanted;
                    clipsChanged = true;
                }
            }
        }

        if (clipsChanged)
        {
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        return did;
    }
}
