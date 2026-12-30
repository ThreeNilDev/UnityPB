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
 * Clearing is deterministic rather than remembered: the lending rule is a
 * pure function of the slot name, so "which clips were borrowed" can be
 * recomputed instead of stored. A slot holding exactly the clip this tool
 * would have lent it is treated as borrowed. The one way that is wrong is if
 * somebody deliberately assigns one clip to two slots, and clearing would
 * then undo that -- which is why the clear names every slot it empties.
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
                report.AppendLine($"  {slot,-22} borrowed {lent.name}");
                changed++;
            }
            else
            {
                // Borrowed is "holds exactly what Lend would have put here",
                // recomputed rather than remembered.
                if (lent == null
                    || !real.TryGetValue(slot, out AnimationClip held)
                    || held != lent)
                    continue;

                overrides[key] = null;
                report.AppendLine($"  {slot,-22} cleared (was {lent.name})");
                changed++;
            }
        }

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
}
