using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/*
 * Measures how fast each locomotion clip actually travels, and which way, and
 * compares that to what the blend tree claims.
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
 * **It reports direction, and it reports clips that are in no slot yet**, and
 * both of those were added on 2026-12-30 for the same reason. The project had
 * just spent two days with a body that walked forward whichever way it moved,
 * because twelve slots held a forward clip, and the thing that would have
 * said so in one line is a direction column. A filename is not evidence:
 * every Mixamo take inside the file is called "mixamo.com", the file name is
 * whatever the downloader typed, and "Run Forward Left" is a diagonal while
 * "Strafe Left" is not -- which is a fact about the motion and not about the
 * words. averageSpeed is a Vector3 and always was; only its magnitude was
 * being read.
 *
 * So the unassigned half exists to be read BEFORE the clips go in slots,
 * which is the moment the information is worth something. It does not assign
 * anything and does not suggest a slot by name: it says which way the body
 * actually travels, in the same vocabulary the slots use, and the decision
 * stays Chris's -- the same line ClipImport and ClipCheck draw.
 *
 * **It writes what it measured down**, to CharacterBuilder.SpeedsPath, and
 * that is the half the body actually feels. The builder gives every child of
 * a blend tree its own playback rate, worked out from the gap between what
 * the clip travels and what its blend position promises -- so a 0.40 m/s
 * strafe and a 1.60 m/s walk can sit on the same ring without either one
 * skating. That rate is this measurement, and nothing else can supply it: a
 * clip with its root motion baked reports no travel at all, which is exactly
 * the state every clip is in by the time the game plays it.
 *
 * Each line carries the clip it was measured for, not just the slot, so
 * swapping a clip and forgetting to re-measure is caught at the next build
 * instead of quietly applying the old clip's correction to the new one.
 *
 * So the loop is: measure -> rebuild. Changing a clip without measuring is
 * the same mistake as changing a C# default and not rebuilding the prefab.
 *
 * Read-only in effect, slow in practice: two reimports per file that has its
 * root motion baked. It is not something to run on every build, which is why
 * it is a menu item and not part of one.
 */
public static class ClipSpeeds
{
    private const string OverridePath =
        "Assets/_Project/Animation/CharacterClips.overrideController";

    // Same two folders ClipImport scans, and for the same reason: anything
    // outside them belongs to a package and is not ours to measure.
    private static readonly string[] SearchFolders =
    {
        "Assets/_Project/Animation",
        "Assets/_Project/Characters",
    };

    /// Every set of clips a body can wear.
    ///
    /// **Each is measured separately and written separately**, because each
    /// has a tree of its own. A blend tree child's playback rate lives in the
    /// AnimatorController, so the base set and the sword set cannot share one
    /// controller and still play their own clips at their own rates. One
    /// measurement file per set, named after the set.
    private static readonly string[] SetPaths =
    {
        OverridePath,
        CharacterBuilder.SwordOverridePath,
    };

    /// One set: where it lives, what it is called, and the slots in it whose
    /// blend position asserts a speed.
    private class ClipSet
    {
        public string Path;
        public string Label;
        public readonly List<(string slot, AnimationClip clip, float filed)> Rows =
            new List<(string, AnimationClip, float)>();
    }

    [MenuItem("Tools/UnityPB/Measure Clip Speeds")]
    public static void Measure()
    {
        List<ClipSet> sets = new List<ClipSet>();

        // Every clip in a slot of ANY set, whether or not that slot asserts a
        // speed, so the unassigned list can leave them out. A clip filed in
        // the sword set is filed.
        HashSet<AnimationClip> placed = new HashSet<AnimationClip>();

        foreach (string path in SetPaths)
        {
            AnimatorOverrideController overrides =
                AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);

            if (overrides == null || overrides.runtimeAnimatorController == null)
            {
                // The base set is the one that has to be there: without it
                // nothing has been built and there is nothing to measure. A
                // variant that does not exist yet is simply not a set.
                if (path != OverridePath)
                    continue;

                Debug.LogWarning(
                    $"ClipSpeeds: no usable override controller at {OverridePath}. " +
                    "Build the TestArena once to generate it.");
                return;
            }

            List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
                new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(pairs);

            ClipSet set = new ClipSet
            {
                Path = path,
                Label = System.IO.Path.GetFileNameWithoutExtension(path),
            };

            foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
            {
                if (pair.Key == null || pair.Value == null || pair.Value.empty)
                    continue;

                placed.Add(pair.Value);

                float filed = FiledSpeed(pair.Key.name);
                if (filed > 0f)
                    set.Rows.Add((pair.Key.name, pair.Value, filed));
            }

            sets.Add(set);
        }

        int rows = 0;
        foreach (ClipSet set in sets)
            rows += set.Rows.Count;

        List<AnimationClip> loose = UnassignedClips(placed);

        if (rows == 0 && loose.Count == 0)
        {
            Debug.Log(
                "ClipSpeeds: no locomotion slot has a clip in it and there are no unassigned "
                + "clips to look at either. Idle, jump, fall and the gestures have no filed "
                + "speed -- they are not placed by velocity.");
            return;
        }

        // One measurement per FILE, not per slot: a clip lent to four slots is
        // one clip and measuring it four times would reimport it eight times.
        Dictionary<AnimationClip, Vector3> measured = new Dictionary<AnimationClip, Vector3>();

        foreach (ClipSet set in sets)
            foreach ((string _, AnimationClip clip, float _) in set.Rows)
                if (!measured.ContainsKey(clip))
                    measured[clip] = MeasureTravel(clip);

        foreach (AnimationClip clip in loose)
            if (!measured.ContainsKey(clip))
                measured[clip] = MeasureTravel(clip);

        StringBuilder report = new StringBuilder();
        report.AppendLine("ClipSpeeds: measured travel against the blend tree's claim.");

        bool anyZero = false;

        foreach (ClipSet set in sets)
        {
            if (set.Rows.Count == 0)
                continue;

            report.AppendLine();
            report.AppendLine($"IN SLOTS -- {set.Label}");
            report.AppendLine(
                $"  {"slot",-22} {"clip",-26} {"filed",7} {"actual",8} {"legs",7}  direction");

            foreach ((string slot, AnimationClip clip, float filed) in set.Rows)
            {
                Vector3 travel = measured[clip];
                float actual = travel.magnitude;
                if (actual <= 0.01f)
                    anyZero = true;

                string legs = actual <= 0.01f
                    ? "?"
                    : (filed / actual).ToString("0.00") + "x";

                report.AppendLine(
                    $"  {slot,-22} {clip.name,-26} {filed,7:0.00} {actual,8:0.00} {legs,7}  "
                    + Direction(travel));
            }
        }

        if (loose.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("IN NO SLOT YET");
            report.AppendLine($"  {"file",-30} {"speed",8}  direction");

            foreach (AnimationClip clip in loose)
            {
                Vector3 travel = measured[clip];
                if (travel.magnitude <= 0.01f)
                    anyZero = true;

                report.AppendLine(
                    $"  {FileName(clip),-30} {travel.magnitude,8:0.00}  " + Direction(travel)
                    + (Unprepared(clip) ? "   <- not comparable, see below" : ""));
            }
        }

        report.AppendLine();
        report.AppendLine(
            "'filed' is the metres per second the blend tree has the slot at. 'actual' is what "
            + "the clip travels when played at normal speed. 'legs' is how much faster the body "
            + "moves than the legs cycle -- 1.00x is no slide, above 1 means the body outruns "
            + "its own feet and they skate forward, which is what reads as the animation going "
            + "ahead of the movement and snapping back at each loop.");

        report.AppendLine();
        report.AppendLine(
            "'direction' is which way the body travels in the clip, as an angle from straight "
            + "ahead: 0 is Forward, +90 Right, 180 Back, -90 Left. It is measured, not read off "
            + "the file name. A clip well off a cardinal is a diagonal and will not sit cleanly "
            + "in a strafe slot -- the blend tree places a slot at one point on two axes, so a "
            + "diagonal clip in a Left slot pulls the body's legs forward every time it goes "
            + "left.");

        report.AppendLine();
        report.AppendLine(
            "Left and right are the BODY'S own, not the camera's: +x is the way the "
            + "character's right hand points. Settled 2026-12-30, and the answer was not the "
            + "one it looked like. Every left/right clip in the Action Adventure Pack measures "
            + "the opposite of its file name -- 'crouched sneaking left' travels right, "
            + "'left cover sneak' travels right, mirrored and consistent across all four. "
            + "Every clip downloaded singly since measures exactly what its name says. So the "
            + "pack's names are the thing that cannot be trusted for a side, and this column "
            + "is what catches it. Check a pack clip's side here before filing it.");

        if (loose.Count > 0)
        {
            report.AppendLine();
            report.AppendLine(
                "A row marked 'not comparable' is a file nobody has run Fix Animation Import "
                + "Settings over yet. Its SPEED is good. Its DIRECTION is measured against a "
                + "frame that turns with the body, where a filed clip's is measured against one "
                + "that does not, so a clean sideways step reads as a diagonal by however much "
                + "the body turns over the clip. Run Fix Animation Import Settings and measure "
                + "again before reading the angle of any of those.");
        }

        if (anyZero)
        {
            report.AppendLine();
            report.AppendLine(
                "A speed of 0.00 and a direction of 'in place' means the clip reported no travel "
                + "at all even with its root motion unbaked, which means it was downloaded In "
                + "Place. An In Place clip has no authored speed to match, so its stride is "
                + "whatever the animator drew and the only fix for slide is the blend position. "
                + "It also means its direction cannot be measured here -- there is nothing "
                + "moving to measure -- so for those the file name is all there is, and the way "
                + "to check one is to put it in a slot and watch it.");
        }

        foreach (ClipSet set in sets)
            WriteSpeeds(set, set.Path == OverridePath ? loose : null, measured, report);

        Debug.Log(report.ToString());
    }

    /// Writes what was measured where the builder can read it, and what was
    /// measured about everything else where a person can read it.
    ///
    /// The builder only wants the slots whose blend position asserts a
    /// speed: an idle, a jump and a gesture are not placed by velocity, so
    /// there is no promise for them to keep and no rate to correct.
    ///
    /// **The unassigned clips go in as comments, and that is the half this
    /// file was missing.** Their numbers are what decides which slot each one
    /// belongs in -- which is a decision taken BEFORE anything is assigned,
    /// and until now those numbers existed only in the console. So the one
    /// reading that actually answers "where does this clip go" was the one
    /// nothing kept. Commented, because the builder must not mistake a loose
    /// clip for a slot, and because a comment is still a diff.
    private static void WriteSpeeds(
        ClipSet set,
        List<AnimationClip> loose,
        Dictionary<AnimationClip, Vector3> measured,
        StringBuilder report)
    {
        string path = CharacterBuilder.SpeedsPathFor(set.Path);

        List<string> lines = new List<string>
        {
            "# Measured by Tools > UnityPB > Measure Clip Speeds.",
            "# The clip set " + set.Label + ".",
            "# slot <tab> clip guid:localid <tab> metres per second.",
            "# CharacterBuilder reads this to set each blend tree child's",
            "# playback rate. Re-measure after changing a clip, then rebuild:",
            "# a line whose clip no longer matches the slot is ignored, and",
            "# the build says which.",
        };

        foreach ((string slot, AnimationClip clip, float _) in set.Rows)
            lines.Add(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}\t{1}\t{2:0.000}",
                slot, CharacterBuilder.ClipIdentity(clip), measured[clip].magnitude));

        if (loose != null && loose.Count > 0)
        {
            lines.Add("#");
            lines.Add("# In no slot, in any set. Speed, then which way the body travels.");
            lines.Add("# Near 1.60 m/s is the walk ring, near 4.40 the run ring;");
            lines.Add("# -90 degrees is a Left slot and +90 a Right one.");

            foreach (AnimationClip clip in loose)
                lines.Add(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "#   {0,-30} {1,8:0.00}  {2}",
                    FileName(clip), measured[clip].magnitude, Direction(measured[clip])));
        }

        System.IO.File.WriteAllLines(path, lines);
        AssetDatabase.ImportAsset(path);

        report.AppendLine();
        report.AppendLine(
            $"Written to {path}. REBUILD BOTH ARENAS to pick it up -- "
            + "the blend tree is where these numbers are spent, and it is generated.");
    }

    /// Every animation clip under the search folders that is in no slot.
    ///
    /// Model files only, so the generated stand-ins in Animation/Slots are not
    /// in here -- they are empty by definition and listing twenty-one of them
    /// would bury the handful of real clips this exists to show.
    ///
    /// **Unity's own preview clips are skipped**, and the first run of this
    /// listed all of them: every imported model carries a hidden
    /// "__preview__mixamo.com" sub-asset beside the real clip, so the report
    /// came out at twice its length with every row doubled. Worse than noise,
    /// they disagree with the real clip -- "running" measured 4.39 m/s and its
    /// preview 2.96 -- because the preview never goes through the unbake, so
    /// its number is whatever the current import settings happen to leave
    /// readable. Two numbers for one clip, one of them wrong, with nothing in
    /// the report to say which.
    private static List<AnimationClip> UnassignedClips(HashSet<AnimationClip> placed)
    {
        List<AnimationClip> loose = new List<AnimationClip>();
        List<string> folders = new List<string>();

        foreach (string folder in SearchFolders)
            if (AssetDatabase.IsValidFolder(folder))
                folders.Add(folder);

        if (folders.Count == 0)
            return loose;

        List<string> paths = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Model", folders.ToArray()))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.IsNullOrEmpty(path) && !paths.Contains(path))
                paths.Add(path);
        }

        paths.Sort();

        foreach (string path in paths)
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
                if (sub is AnimationClip clip && !clip.empty && !placed.Contains(clip)
                    && !IsPreview(clip))
                    loose.Add(clip);

        return loose;
    }

    /// A file nobody has run Fix Animation Import Settings over, which is
    /// every freshly downloaded one.
    ///
    /// Its direction is measured in a DIFFERENT FRAME from an already-filed
    /// clip's, and the two cannot be compared. A filed clip has Bake Into Pose
    /// Rotation on, so the body's facing is fixed in the pose and the root's
    /// travel is read against a frame that does not turn. A fresh file has no
    /// per-clip settings at all, so the rotation is still being extracted and
    /// the travel is read against a frame that rotates with the body -- which
    /// smears a clean sideways step into something diagonal, by however much
    /// the body turns over the clip.
    ///
    /// The order that follows is the opposite of the obvious one. Measuring
    /// first is quicker, because nothing has to be unbaked and put back. It is
    /// also meaningless: Fix Animation Import Settings FIRST, then measure.
    private static bool Unprepared(AnimationClip clip)
    {
        ModelImporter importer =
            AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as ModelImporter;

        return importer != null
            && (importer.clipAnimations == null || importer.clipAnimations.Length == 0);
    }

    /// Unity's hidden preview clip, which is not a clip anybody assigns.
    private static bool IsPreview(AnimationClip clip) =>
        clip.name.StartsWith("__preview__")
        || (clip.hideFlags & HideFlags.HideInHierarchy) != 0;

    /// The file a clip came out of, which is what the Project window shows and
    /// therefore what Chris is looking at. The clip's own name is no use until
    /// ClipImport has renamed it: every Mixamo take is called "mixamo.com".
    private static string FileName(AnimationClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        string file = System.IO.Path.GetFileNameWithoutExtension(path);

        return clip.name == file || string.IsNullOrEmpty(file)
            ? clip.name
            : $"{file} [{clip.name}]";
    }

    /// Which way the clip travels, in the slots' own vocabulary, plus the
    /// angle it is really at so a diagonal cannot hide inside a cardinal.
    private static string Direction(Vector3 travel)
    {
        Vector2 planar = new Vector2(travel.x, travel.z);
        if (planar.magnitude <= 0.01f)
            return "in place";

        // Unity's convention: +z is forward, +x is right, and a clockwise
        // angle from forward is what the slot names count in.
        float angle = Mathf.Atan2(planar.x, planar.y) * Mathf.Rad2Deg;

        string nearest = Nearest(angle, out float off);
        string shape = Mathf.Abs(off) < 22.5f ? nearest : nearest + "-ish, a diagonal";

        return $"{shape} ({angle:0}deg)";
    }

    /// The cardinal this angle is closest to, and how far off it is.
    private static string Nearest(float angle, out float off)
    {
        string[] names = { "Forward", "Right", "Back", "Left" };
        float[] angles = { 0f, 90f, 180f, -90f };

        string best = names[0];
        off = 180f;

        for (int i = 0; i < names.Length; i++)
        {
            float delta = Mathf.DeltaAngle(angle, angles[i]);
            if (Mathf.Abs(delta) < Mathf.Abs(off))
            {
                off = delta;
                best = names[i];
            }
        }

        return best;
    }

    /// What the blend tree claims, in m/s, for a slot. Zero for the slots that
    /// are not placed by velocity at all.
    ///
    /// These read CharacterBuilder's constants rather than copying them, and
    /// that is a reversal. They were a deliberate copy, on the argument that a
    /// reader asking "what did you claim" should break loudly if the two ever
    /// disagreed. What actually happened is that the constants moved -- the
    /// walk from 2 to 1.6 and the run from 5 to 4.4, filed under the clips'
    /// own measured speeds -- and the copy went on reporting the old numbers
    /// as the tree's claim. Loud, and wrong, which is the worst of both.
    ///
    /// The caveat that remains: these are the constants the builder WOULD
    /// write, not what Character.controller holds. A tree built before a
    /// constant changed still has the old position in it until the arena is
    /// rebuilt, and this will not say so. Reading the blend tree itself is
    /// the honest fix and is a bigger job than this tool is.
    private static float FiledSpeed(string slot)
    {
        if (slot.StartsWith("Stand_Walk"))
            return CharacterBuilder.WalkSpeed;
        if (slot.StartsWith("Stand_Run"))
            return CharacterBuilder.RunSpeed;
        if (slot.StartsWith("Crouch_Walk"))
            return CharacterBuilder.CrouchSpeed;
        if (slot.StartsWith("Prone_Crawl"))
            return CharacterBuilder.CrawlSpeed;

        return 0f;
    }

    /// How far the clip travels per second, in metres, as a vector in the
    /// clip's own space, with its root motion readable. Restores the import
    /// settings it had to change.
    private static Vector3 MeasureTravel(AnimationClip clip)
    {
        string path = AssetDatabase.GetAssetPath(clip);
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;

        // A hand-made .anim has no importer and nothing to unbake; whatever it
        // reports is already the truth.
        if (importer == null)
            return clip.averageSpeed;

        ModelImporterClipAnimation[] clips = importer.clipAnimations;

        // An empty clipAnimations is a file nobody has set per-clip settings
        // on, which means nothing is baked and the travel is already readable.
        // That is the state every freshly downloaded FBX is in, and it is why
        // this can be run before Fix Animation Import Settings as well as
        // after it.
        if (clips == null || clips.Length == 0)
            return clip.averageSpeed;

        ModelImporterClipAnimation match = null;
        foreach (ModelImporterClipAnimation candidate in clips)
            if (candidate.name == clip.name)
            {
                match = candidate;
                break;
            }

        // Already unbaked, which is where every clip should be: the travel is
        // extracted as root motion and averageSpeed reports it directly.
        if (match == null || !match.lockRootPositionXZ)
            return clip.averageSpeed;

        // Baked XZ is a fault in this project, not a state to restore. It is
        // what leaves the mesh walking away from its collider, so unbaking is
        // the fix as well as what makes the travel readable -- and putting it
        // back, which this used to do, would have quietly re-broken every clip
        // it measured. Fix Animation Import Settings sets this too; measuring
        // a clip nobody has run that over just gets there first.
        match.lockRootPositionXZ = false;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        // Reload: the clip object this was handed is the old import.
        AnimationClip fresh = Reload(path, clip.name);
        return fresh != null ? fresh.averageSpeed : Vector3.zero;
    }

    private static AnimationClip Reload(string path, string name)
    {
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            if (sub is AnimationClip found && found.name == name)
                return found;

        return null;
    }
}
