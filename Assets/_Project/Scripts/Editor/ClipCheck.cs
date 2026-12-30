using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/*
 * Reports what is in the 21 animation slots, and what is wrong with it.
 *
 * Tools > UnityPB > Check Animation Clips.
 *
 * There are 21 slots and each clip needs four things set on import -- Humanoid
 * rig, Loop Time where the slot loops, and Bake Into Pose on two of the three root
 * transform channels. That is 84 settings, every one of which fails silently:
 * a clip with the wrong rig simply does not retarget, and one without its root
 * baked walks the body away from its own collider a few centimetres at a time.
 * Neither says anything in the console. This says it instead.
 *
 * It only reads. Nothing here changes an importer, a clip or the controller,
 * because the fix for most of what it finds is a tick box in the inspector and
 * a human deciding which clip belongs where.
 *
 * The whole-stance summary at the end is the part worth reading first. Filling
 * clips is all or nothing per stance: the moment any slot anywhere has a real
 * clip, the Animator drives the body and every slot still empty plays Unity's
 * default humanoid pose -- a half-crouch with the arms out. Offline the
 * hitboxes ride those bones, so an unfilled stance is not only ugly, it is a
 * different shape to shoot at. So the useful question is never "how many clips
 * do I have", it is "which stances are safe to test", and that is what the
 * summary answers.
 */
public static class ClipCheck
{
    private const string OverridePath =
        "Assets/_Project/Animation/CharacterClips.overrideController";

    /// Selects the override controller and flashes it in the Project
    /// window, because "drag the clip into its slot" is useless advice if
    /// finding the slots is the hard part -- and it is, since the asset is
    /// four folders deep and is one of three files in that folder whose names
    /// all begin "Character".
    [MenuItem("Tools/UnityPB/Select Clip Slots")]
    public static void Select()
    {
        Object asset = AssetDatabase.LoadAssetAtPath<Object>(OverridePath);

        if (asset == null)
        {
            Debug.LogWarning(
                $"ClipCheck: nothing at {OverridePath}. Build the TestArena " +
                "once (Tools > UnityPB > Rebuild Test Arena) to generate it.");
            return;
        }

        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
        Debug.Log(
            $"The 21 clip slots are at {OverridePath}, now selected. The " +
            "Inspector lists them as Original (the slot name, read-only) " +
            "against Override (the clip you put in it).");
    }

    [MenuItem("Tools/UnityPB/Check Animation Clips")]
    public static void Check()
    {
        AnimatorOverrideController overrides =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);

        if (overrides == null)
        {
            Debug.LogWarning(
                $"ClipCheck: no override controller at {OverridePath}. " +
                "Build the TestArena once to generate it.");
            return;
        }

        // Slot name -> the real clip dropped into it, where there is one. The
        // override controller keys its slots by the empty stand-in clips, so
        // the key's name is the slot's name.
        List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrides.GetOverrides(pairs);

        Dictionary<string, AnimationClip> filled = new Dictionary<string, AnimationClip>();

        // Slots overridden with their own stand-in. That is a no-op, and it
        // has to be told apart from an untouched slot: "you have not started"
        // and "you did 21 things and none of them counted" are different
        // problems with different fixes, and the second one looks exactly
        // like the first from here.
        List<string> standIns = new List<string>();

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
        {
            if (pair.Key == null || pair.Value == null)
                continue;

            // An empty clip in a slot is the stand-in, not an assignment.
            if (pair.Value.empty)
            {
                if (pair.Value == pair.Key)
                    standIns.Add(pair.Key.name);
                continue;
            }

            filled[pair.Key.name] = pair.Value;
        }

        bool problemsFromStandIns = false;

        StringBuilder report = new StringBuilder();
        report.AppendLine($"ClipCheck: {filled.Count} of {CharacterBuilder.SlotCount} slots filled.");
        report.AppendLine();

        if (standIns.Count > 0)
        {
            report.AppendLine(
                $"{standIns.Count} slots hold their OWN stand-in clip, which does " +
                "nothing: Stand_Idle overridden with Stand_Idle leaves the slot as " +
                "empty as it started.");
            report.AppendLine(
                "  The stand-ins live in Assets/_Project/Animation/Slots/ and are " +
                "named for the slots, so dragging one into the row that bears its " +
                "name looks right and is a no-op. The clip you want is INSIDE an " +
                "FBX -- expand the model file in the Project window and take the " +
                "one with the triangle icon.");
            report.AppendLine($"  {string.Join(", ", standIns)}");
            report.AppendLine();
            problemsFromStandIns = true;
        }

        int problems = 0;
        if (problemsFromStandIns)
            problems++;
        HashSet<string> brokenStances = new HashSet<string>();
        HashSet<string> emptyStances = new HashSet<string>();
        HashSet<string> allStances = new HashSet<string>();

        for (int i = 0; i < CharacterBuilder.SlotCount; i++)
        {
            string slot = CharacterBuilder.SlotName(i);
            string stance = StanceOf(slot);
            allStances.Add(stance);

            if (!filled.TryGetValue(slot, out AnimationClip clip))
            {
                report.AppendLine($"  {slot,-22} empty");
                emptyStances.Add(stance);
                continue;
            }

            string faults = Faults(clip, CharacterBuilder.SlotLoops(i));
            if (string.IsNullOrEmpty(faults))
            {
                report.AppendLine($"  {slot,-22} {clip.name}");
            }
            else
            {
                report.AppendLine($"  {slot,-22} {clip.name}  <-- {faults}");
                brokenStances.Add(stance);
                problems++;
            }
        }

        report.AppendLine();

        if (filled.Count == 0 && standIns.Count > 0)
        {
            // Not "working as intended": somebody has been in here and every
            // one of their assignments was a no-op. Saying it is fine would
            // be the most misleading thing this tool could print.
            report.AppendLine(
                "So nothing is assigned after all, and every body still uses " +
                "PlaceholderPose. Fix the stand-in slots above and run this again.");
        }
        else if (filled.Count == 0)
        {
            report.AppendLine(
                "Nothing assigned, so every body uses PlaceholderPose: the hand-posed " +
                "stand-in. That is working as intended, not a fault.");
        }
        else
        {
            report.AppendLine("Stances, which is what actually matters:");
            foreach (string stance in allStances)
            {
                string verdict =
                    brokenStances.Contains(stance) ? "clips have problems, see above"
                    : emptyStances.Contains(stance) ? "INCOMPLETE -- unfilled slots play Unity's default pose"
                    : "complete, safe to test";
                report.AppendLine($"  {stance,-8} {verdict}");
            }

            report.AppendLine();
            report.AppendLine(
                "Any clip anywhere switches PlaceholderPose off for the whole body, so " +
                "an incomplete stance is a half-crouch with the arms out -- and offline " +
                "the hitboxes take that shape too.");
        }

        if (problems > 0)
            Debug.LogWarning(report.ToString());
        else
            Debug.Log(report.ToString());
    }

    /// Which stance a slot belongs to, from its name.
    private static string StanceOf(string slot)
    {
        int split = slot.IndexOf('_');
        return split > 0 ? slot.Substring(0, split) : slot;
    }

    /// What is wrong with the clip in a slot, as a short phrase, or empty if
    /// nothing is.
    ///
    /// The three root-transform flags are read off the importer rather than
    /// off the clip, because that is where "Bake Into Pose" lives:
    /// lockRootRotation, lockRootHeightY and lockRootPositionXZ on the
    /// ModelImporterClipAnimation are the three tick boxes, however little
    /// their names suggest it.
    ///
    /// **Two of the three want baking and the third wants the opposite.**
    /// Rotation and height are shapes of the pose -- a prone body is lying
    /// down, a crouched one is held low -- and baking keeps that shape.
    /// Horizontal travel is displacement, which belongs to the controller,
    /// and baking it leaves the mesh walking away from the collider and
    /// snapping back each loop. See ClipImport for the whole of it.
    private static string Faults(AnimationClip clip, bool shouldLoop)
    {
        List<string> faults = new List<string>();

        string path = AssetDatabase.GetAssetPath(clip);
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;

        if (importer == null)
        {
            // Not from a model file: a hand-made .anim, or a clip inside some
            // other asset. Only the clip's own settings can be checked.
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (shouldLoop && !settings.loopTime)
                faults.Add("Loop Time off");

            if (!clip.humanMotion)
                faults.Add("not a humanoid clip, so it will not retarget");

            return string.Join(", ", faults);
        }

        if (importer.animationType != ModelImporterAnimationType.Human)
            faults.Add($"rig is {importer.animationType}, not Humanoid");

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            clips = importer.defaultClipAnimations;

        ModelImporterClipAnimation match = null;
        if (clips != null)
            foreach (ModelImporterClipAnimation candidate in clips)
                if (candidate.name == clip.name)
                {
                    match = candidate;
                    break;
                }

        if (match == null)
            return string.Join(", ", faults);

        if (shouldLoop && !match.loopTime)
            faults.Add("Loop Time off");

        if (!match.lockRootRotation)
            faults.Add("root rotation not baked into pose");
        if (!match.lockRootHeightY)
            faults.Add("root Y not baked into pose");
        if (match.lockRootPositionXZ)
            faults.Add("root XZ IS baked into pose, so the mesh walks off its collider");

        return string.Join(", ", faults);
    }
}
