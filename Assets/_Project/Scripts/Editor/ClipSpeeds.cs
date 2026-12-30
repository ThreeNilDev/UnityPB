using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/*
 * Measures how fast each locomotion clip actually travels, and compares it to
 * the speed the blend tree has it filed under.
 *
 * Tools > UnityPB > Measure Clip Speeds.
 *
 * This answers one question: why do the feet slide. A blend tree position is
 * a claim in metres per second -- CharacterBuilder files the walk at 2 m/s
 * and the run at 5, because PlayerMovement moves the body at 5. If the clip in
 * that slot was authored at a different pace, the body covers ground at one
 * speed while its legs cycle at another, and the feet skate. Mixamo does not
 * publish the speed of anything, so the only way to know is to measure it.
 *
 * That comment has been in CharacterBuilder since the blend trees were built:
 * "If a clip's feet slide, move its position to the clip's own speed." This is
 * the tool for finding out what that speed is.
 *
 * **It has to unbake the root motion to see anything, and that is the whole
 * awkwardness of it.** Root Transform Position XZ is baked into the pose on
 * every clip here, deliberately -- that is what makes a travelling clip play
 * in place while the game drives the position itself. But baking is exactly
 * what hides the travel: Mecanim stops extracting the horizontal root motion,
 * so AnimationClip.averageSpeed reads zero and there is nothing left to
 * measure. So each file is unbaked, reimported, measured, and put back,
 * inside a try/finally. Nothing is left changed, and the report says so.
 *
 * Read-only in effect, slow in practice: two reimports per file. It is not
 * something to run on every build, which is why it is a menu item and not
 * part of one.
 */
public static class ClipSpeeds
{
    private const string OverridePath =
        "Assets/_Project/Animation/CharacterClips.overrideController";

    [MenuItem("Tools/UnityPB/Measure Clip Speeds")]
    public static void Measure()
    {
        AnimatorOverrideController overrides =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);

        if (overrides == null || overrides.runtimeAnimatorController == null)
        {
            Debug.LogWarning(
                $"ClipSpeeds: no usable override controller at {OverridePath}. " +
                "Build the TestArena once to generate it.");
            return;
        }

        List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrides.GetOverrides(pairs);

        // Slot -> clip, for the slots whose speed the blend tree asserts.
        List<(string slot, AnimationClip clip, float filed)> rows =
            new List<(string, AnimationClip, float)>();

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
        {
            if (pair.Key == null || pair.Value == null || pair.Value.empty)
                continue;

            float filed = FiledSpeed(pair.Key.name);
            if (filed > 0f)
                rows.Add((pair.Key.name, pair.Value, filed));
        }

        if (rows.Count == 0)
        {
            Debug.Log(
                "ClipSpeeds: no locomotion slot has a clip in it, so there is nothing whose "
                + "speed the blend tree is asserting. Idle, jump, fall and the gestures have no "
                + "filed speed -- they are not placed by velocity.");
            return;
        }

        // One measurement per FILE, not per slot: a clip lent to four slots is
        // one clip and measuring it four times would reimport it eight times.
        Dictionary<AnimationClip, float> measured = new Dictionary<AnimationClip, float>();
        foreach ((string _, AnimationClip clip, float _) in rows)
            if (!measured.ContainsKey(clip))
                measured[clip] = MeasureTravelSpeed(clip);

        StringBuilder report = new StringBuilder();
        report.AppendLine("ClipSpeeds: measured travel speed against the blend tree's claim.");
        report.AppendLine();
        report.AppendLine($"  {"slot",-22} {"clip",-26} {"filed",7} {"actual",8} {"legs",7}");

        bool anyZero = false;
        foreach ((string slot, AnimationClip clip, float filed) in rows)
        {
            float actual = measured[clip];
            if (actual <= 0.01f)
                anyZero = true;

            string legs = actual <= 0.01f
                ? "?"
                : (filed / actual).ToString("0.00") + "x";

            report.AppendLine(
                $"  {slot,-22} {clip.name,-26} {filed,7:0.00} {actual,8:0.00} {legs,7}");
        }

        report.AppendLine();
        report.AppendLine(
            "'filed' is the metres per second the blend tree has the slot at. 'actual' is what "
            + "the clip travels when played at normal speed. 'legs' is how much faster the body "
            + "moves than the legs cycle -- 1.00x is no slide, above 1 means the body outruns "
            + "its own feet and they skate forward, which is what reads as the animation going "
            + "ahead of the movement and snapping back at each loop.");

        if (anyZero)
        {
            report.AppendLine();
            report.AppendLine(
                "A '?' means the clip reported no travel at all even with its root motion "
                + "unbaked, which means it was downloaded In Place. An In Place clip has no "
                + "authored speed to match, so its stride is whatever the animator drew and the "
                + "only fix for slide is the blend position.");
        }

        Debug.Log(report.ToString());
    }

    /// What the blend tree claims, in m/s, for a slot. Zero for the slots that
    /// are not placed by velocity at all.
    ///
    /// These mirror CharacterBuilder's own constants. Deliberately a copy
    /// rather than a reference: they are private there because they define
    /// the trees, and this is a reader asking "what did you claim", which
    /// should break loudly if the two ever disagree rather than silently
    /// track a change.
    private static float FiledSpeed(string slot)
    {
        if (slot.StartsWith("Stand_Walk"))
            return 2f;
        if (slot.StartsWith("Stand_Run"))
            return 5f;
        if (slot.StartsWith("Crouch_Walk"))
            return 3f;
        if (slot.StartsWith("Prone_Crawl"))
            return 1.5f;

        return 0f;
    }

    /// How far the clip travels per second, in metres, with its root motion
    /// readable. Restores the import settings it had to change.
    private static float MeasureTravelSpeed(AnimationClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;

        // A hand-made .anim has no importer and nothing to unbake; whatever it
        // reports is already the truth.
        if (importer == null)
            return clip.averageSpeed.magnitude;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
            return clip.averageSpeed.magnitude;

        ModelImporterClipAnimation match = null;
        foreach (ModelImporterClipAnimation candidate in clips)
            if (candidate.name == clip.name)
            {
                match = candidate;
                break;
            }

        if (match == null || !match.lockRootPositionXZ)
            return clip.averageSpeed.magnitude;

        try
        {
            match.lockRootPositionXZ = false;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            // Reload: the clip object this was handed is the old import.
            AnimationClip fresh = Reload(path, clip.name);
            return fresh != null ? fresh.averageSpeed.magnitude : 0f;
        }
        finally
        {
            // Put it back however the measurement went. A tool that leaves the
            // root motion unbaked would hand the body a drifting walk and
            // nothing would say why.
            match.lockRootPositionXZ = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
    }

    private static AnimationClip Reload(string path, string name)
    {
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            if (sub is AnimationClip found && found.name == name)
                return found;

        return null;
    }
}
