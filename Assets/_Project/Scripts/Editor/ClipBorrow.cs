using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEditor.Animations;

/*
 * Lends a filled slot's clip to the empty slots around it, so a part-filled
 * stance can be walked around in.
 *
 * Tools > UnityPB > Borrow Clips For Empty Slots
 * Tools > UnityPB > Clear Borrowed Clips
 *
 * This is a STOPGAP and says so in every message it prints. The honest fix
 * for an empty slot is a clip in it; what this buys is the difference between
 * "wrong but legible" and "unusable", while the missing clips are downloaded.
 *
 * The problem it solves is not that empty slots look bad. It is that a blend
 * tree blends TOWARD them. Stand has nine positions driven by velocity, so
 * with only the forward clips filled, any sideways or backward component
 * blends the real walk against Unity's default half-crouch at a weight that
 * changes every frame -- which does not read as a wrong pose, it reads as the
 * body juddering, and it is loudest in the shadow, where there is no texture
 * to look at instead. Lending the forward walk sideways gives the tree
 * something coherent to blend to: the body moonwalks, which is wrong, and
 * holds still while it does it, which is the point.
 *
 * What it will NOT lend:
 *
 *  - **Air**, because a jump borrowed from a walk is not a worse jump, it is
 *    nonsense, and the two Air slots are the ones Chris's pack already fills.
 *  - **Gesture**, because those are one-shots fired by a cast, they are
 *    masked to the upper body, and nothing blends toward them -- an empty
 *    gesture simply does not play, which is the correct behaviour for an
 *    ability whose animation has not been chosen yet.
 *
 * **Clearing is remembered, not recomputed, and that was a correction.** The
 * first version worked out which slots were borrowed by re-running the
 * lending rule and treating "holds exactly what Lend would put here" as
 * borrowed, on the grounds that the rule is a pure function of the slot name
 * and so needs no storage. It is a pure function of the slot name AND of
 * what is currently filled -- and lending changes what is currently filled,
 * so borrowing is not idempotent under its own inverse. Both directions went
 * wrong, and both were real on Chris's controller:
 *
 *  - It would have **cleared a hand assignment**. `Crouch_WalkLeft` holds the
 *    sneak-left clip because Chris put it there; `Crouch_WalkForward` then
 *    borrowed the same clip, and the recompute cannot tell the two apart.
 *  - It would have **missed a borrowed clip**. `Prone_Idle` borrowed `idle`
 *    from `Stand_Idle` when nothing else was filled. By clearing time
 *    `Prone_CrawlForward` held a borrowed sneak, which is a nearer donor, so
 *    the recompute expected a clip that was not there and left the slot.
 *
 * So the lend writes down what it did, in a committed text file beside the
 * controller rather than in `EditorPrefs` -- Chris builds on two machines and
 * a per-machine note would be absent on one of them.
 *
 * **The record names the clip, not just the slot, and that is the whole of
 * its safety.** The first version listed slot names alone, and within a day
 * it was pointed at six clips it must never touch: Chris borrowed into the
 * six empty Stand slots, then downloaded real clips and filed them in those
 * same six. The record still said "borrowed", so a clear would have deleted
 * six clips he had just gone and fetched -- the exact loss the record was
 * added to prevent, in the opposite direction.
 *
 * A slot is cleared only if it STILL HOLDS THE CLIP THAT WAS LENT TO IT.
 * Replaced by hand, and it is not this tool's any more. That makes the record
 * a claim that can be checked rather than one that has to be believed, which
 * is the property the recompute was reaching for and missed.
 */
public static class ClipBorrow
{
    private const string OverridePath =
        "Assets/_Project/Animation/CharacterClips.overrideController";

    [MenuItem("Tools/UnityPB/Borrow Clips For Empty Slots")]
    public static void Borrow() => Run(lend: true);

    [MenuItem("Tools/UnityPB/Clear Borrowed Clips")]
    public static void ClearBorrowed() => Run(lend: false);

    private static void Run(bool lend)
    {
        AnimatorOverrideController overrides =
            AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);

        if (overrides == null || overrides.runtimeAnimatorController == null)
        {
            Debug.LogWarning(
                $"ClipBorrow: no usable override controller at {OverridePath}. " +
                "Build the TestArena once to generate it.");
            return;
        }

        List<KeyValuePair<AnimationClip, AnimationClip>> pairs =
            new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrides.GetOverrides(pairs);

        // Slot name -> the real clip in it, and slot name -> its key, which is
        // the stand-in the controller is keyed by.
        Dictionary<string, AnimationClip> real = new Dictionary<string, AnimationClip>();
        Dictionary<string, AnimationClip> keys = new Dictionary<string, AnimationClip>();

        foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
        {
            if (pair.Key == null)
                continue;

            keys[pair.Key.name] = pair.Key;

            // An empty clip in a slot is the stand-in, assigned or not, and
            // counts as nothing in it.
            if (pair.Value != null && !pair.Value.empty)
                real[pair.Key.name] = pair.Value;
        }

        // Slot -> the identity of the clip lent to it. See the header for why
        // this is remembered, and why it names the clip and not just the slot.
        Dictionary<string, string> recorded = LoadRecord();
        bool trustRecord = !lend && recorded.Count > 0;

        StringBuilder report = new StringBuilder();
        int changed = 0;

        for (int i = 0; i < CharacterBuilder.SlotCount; i++)
        {
            string slot = CharacterBuilder.SlotName(i);
            if (!keys.TryGetValue(slot, out AnimationClip key))
                continue;

            AnimationClip lent = Lend(slot, real);

            if (lend)
            {
                // Only ever into a slot that has nothing. A real assignment is
                // never overwritten, which is what makes this safe to run at
                // any point while filling slots by hand.
                if (lent == null || real.ContainsKey(slot))
                    continue;

                overrides[key] = lent;
                recorded[slot] = Identity(lent);
                report.AppendLine($"  {slot,-22} borrowed {lent.name}");
                changed++;
            }
            else if (trustRecord)
            {
                // Only if the slot still holds the very clip that was lent to
                // it. A hand assignment that happens to duplicate a lend is
                // left alone, a lend whose donor has since changed is still
                // found, and a slot somebody has filled properly since is not
                // this tool's to empty.
                if (!recorded.TryGetValue(slot, out string lentId)
                    || !real.TryGetValue(slot, out AnimationClip held)
                    || Identity(held) != lentId)
                    continue;

                overrides[key] = null;
                report.AppendLine($"  {slot,-22} cleared (was {held.name})");
                changed++;
            }
            else
            {
                // No record. Fall back to "holds exactly what Lend would have
                // put here", which is wrong in both directions -- see header.
                if (lent == null
                    || !real.TryGetValue(slot, out AnimationClip held)
                    || held != lent)
                    continue;

                overrides[key] = null;
                report.AppendLine($"  {slot,-22} cleared (was {lent.name})");
                changed++;
            }
        }

        // The record is spent either way: a clear that found nothing still
        // means there is nothing recorded to find next time.
        if (trustRecord)
            DeleteRecord();

        if (changed == 0)
        {
            Debug.Log(
                lend
                    ? "ClipBorrow: nothing to lend. Either every slot that can borrow already "
                      + "has a clip, or no stance has a filled slot to borrow from -- a stance "
                      + "with nothing in it at all has no donor, by design."
                    : "ClipBorrow: no borrowed clips to clear.");
            return;
        }

        EditorUtility.SetDirty(overrides);
        AssetDatabase.SaveAssets();

        if (lend)
            SaveRecord(recorded);

        if (lend)
        {
            Debug.LogWarning(
                $"ClipBorrow: lent clips into {changed} empty slots. THIS IS A STOPGAP -- the "
                + "body will walk sideways and backwards using its forward animation, which is "
                + "wrong and is meant to be. What it fixes is the juddering: the blend tree now "
                + "has a coherent pose to blend toward instead of Unity's default half-crouch.\n"
                + report
                + "\nDrop a real clip on top of any of these to replace it, or "
                + "Tools > UnityPB > Clear Borrowed Clips to put them back to empty. Run "
                + "Tools > UnityPB > Fix Animation Import Settings afterwards so the borrowed "
                + "clips get the Loop Time their new slots want.");
        }
        else
        {
            Debug.Log($"ClipBorrow: cleared {changed} borrowed slots.\n" + report);
        }
    }

    /// Which clip this slot should borrow, or null if it should borrow none.
    ///
    /// A pure function of the slot name and what is currently filled, which
    /// is what lets the clear recompute instead of remember.
    private static AnimationClip Lend(string slot, Dictionary<string, AnimationClip> real)
    {
        int split = slot.IndexOf('_');
        if (split <= 0)
            return null;

        string stance = slot.Substring(0, split);
        string motion = slot.Substring(split + 1);

        // Air and Gesture never borrow. See the header.
        if (stance == "Air" || stance == "Gesture")
            return null;

        foreach (string candidate in Candidates(stance, motion))
            if (candidate != slot && real.TryGetValue(candidate, out AnimationClip clip))
                return clip;

        return null;
    }

    /// Donor slots to try, best first.
    private static IEnumerable<string> Candidates(string stance, string motion)
    {
        // An idle borrows its OWN stance before it borrows another stance's
        // idle, and that ordering is the one judgement call in here.
        //
        // The two wrong answers are not equally wrong. A crouched body shown
        // standing is a gameplay lie -- it reads as a taller target, and its
        // head appears over cover that it is actually behind, which is a
        // thing a player would shoot at and miss. A crouched body sneaking
        // on the spot is merely obviously a placeholder. Stance is what the
        // pose has to get right; stillness is cosmetic.
        //
        // So a stance with any clip at all keeps its own silhouette, and
        // only a completely empty stance falls back across to another one.
        if (motion == "Idle")
        {
            foreach (string direction in Directions)
                yield return stance + "_Walk" + direction;
            foreach (string direction in Directions)
                yield return stance + "_Crawl" + direction;

            yield return "Crouch_Idle";
            yield return "Stand_Idle";
            yield break;
        }

        // Directional locomotion. Prefer the same stance and the same gait
        // going forward, then anything of that gait, then the slower gait,
        // then the same stance's idle as a last resort -- a body that slides
        // along in an idle pose is still better than one blending into a
        // half-crouch it never reaches.
        string gait = Gait(motion);

        yield return stance + "_" + gait + "Forward";
        foreach (string direction in Directions)
            yield return stance + "_" + gait + direction;

        if (gait == "Run")
        {
            yield return stance + "_WalkForward";
            foreach (string direction in Directions)
                yield return stance + "_Walk" + direction;
        }

        if (gait == "Crawl")
        {
            yield return "Crouch_WalkForward";
            foreach (string direction in Directions)
                yield return "Crouch_Walk" + direction;
        }

        yield return stance + "_Idle";
        yield return "Stand_Idle";
    }

    private static readonly string[] Directions = { "Forward", "Back", "Left", "Right" };

    /// Walk / Run / Crawl, off the front of the motion name.
    private static string Gait(string motion)
    {
        if (motion.StartsWith("Run"))
            return "Run";
        if (motion.StartsWith("Crawl"))
            return "Crawl";

        return "Walk";
    }

    /// One slot name a line, beside the controller, committed. A plain text
    /// file rather than a ScriptableObject because nothing at runtime reads
    /// it and a text asset is readable in a diff, which matters for a file
    /// whose whole job is to say what a tool did.
    private const string RecordPath =
        "Assets/_Project/Animation/CharacterClips.borrowed.txt";

    /// A clip's identity: its file and its id within that file, which is what
    /// survives a rename and what tells two clips of the same name apart.
    private static string Identity(AnimationClip clip)
    {
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                   clip, out string guid, out long local)
            ? guid + ":" + local
            : clip.name;
    }

    private static Dictionary<string, string> LoadRecord()
    {
        Dictionary<string, string> slots = new Dictionary<string, string>();

        if (!System.IO.File.Exists(RecordPath))
            return slots;

        int old = 0;

        foreach (string line in System.IO.File.ReadAllLines(RecordPath))
        {
            string text = line.Trim();
            if (text.Length == 0 || text.StartsWith("#"))
                continue;

            string[] parts = text.Split('\t');

            // A line with no clip on it comes from the first version of this
            // file, which recorded slot names alone. It is not safe to act on
            // -- the slot may have been filled properly since -- so it is
            // dropped and the fallback handles that slot instead.
            if (parts.Length < 2)
            {
                old++;
                continue;
            }

            slots[parts[0]] = parts[1];
        }

        if (old > 0)
            Debug.LogWarning(
                $"ClipBorrow: {RecordPath} has {old} lines from an older format that named the "
                + "slot without the clip lent to it. Those cannot be cleared safely, because a "
                + "slot filled by hand since would look identical, so they are ignored. Run "
                + "Borrow Clips For Empty Slots again to rewrite the record.");

        return slots;
    }

    private static void SaveRecord(Dictionary<string, string> slots)
    {
        List<string> lines = new List<string>
        {
            "# Slots Tools > UnityPB > Borrow Clips For Empty Slots filled in,",
            "# and the clip lent to each. Clear Borrowed Clips empties a slot",
            "# only while it still holds that clip, so a slot filled by hand",
            "# since is safe, and then deletes this file.",
        };

        // Slot order rather than the order they were lent, so the file reads
        // the same whatever order the slots were filled by hand.
        for (int i = 0; i < CharacterBuilder.SlotCount; i++)
        {
            string slot = CharacterBuilder.SlotName(i);
            if (slots.TryGetValue(slot, out string id))
                lines.Add(slot + "\t" + id);
        }

        System.IO.File.WriteAllLines(RecordPath, lines);
        AssetDatabase.ImportAsset(RecordPath);
    }

    private static void DeleteRecord()
    {
        if (System.IO.File.Exists(RecordPath))
            AssetDatabase.DeleteAsset(RecordPath);
    }
}
