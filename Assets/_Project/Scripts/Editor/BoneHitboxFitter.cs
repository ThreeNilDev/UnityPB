using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/*
 * Puts a Hitbox on every part of a humanoid skeleton that should take a
 * different amount of damage: head, torso, upper and lower arms, hands,
 * thighs, shins and feet. Each one is a child of its bone, so the animation
 * carries it — a crouch tucks the legs in, a strafe swings them, a raised arm
 * takes its hitbox with it — and the shape that can be shot is the shape on
 * screen.
 *
 * Rig-agnostic. Bones are looked up by humanoid role (HumanBodyBones), never
 * by name, and every box is oriented from where the bones actually are in the
 * rest pose rather than from the bones' own axes, which differ between rigs.
 * So the same fit works on the generated mannequin, a Mixamo character and a
 * model rigged for Kinect clips. Sizes scale with the skeleton's height.
 *
 * The body must be in its rest pose (a T-pose) when this runs.
 *
 * Zones are written through SerializedObject, never set directly: that is
 * known risk 2 in CLAUDE.md, and what broke main's first builder.
 *
 * Neck shots count as torso. A neck is narrow enough that whether it counts
 * as head is a rules question, and the safe default is the smaller number.
 * Change it in Fit() if Chris wants it the other way.
 */
public static class BoneHitboxFitter
{
    private const string Prefix = "Hitbox ";
    private const float ReferenceHeight = 1.6f; // head bone above the feet, on the mannequin

    // The model's forward for the fit in progress. Editor-only and
    // single-threaded, so a static is simpler than threading it through.
    private static Vector3 fitForward = Vector3.forward;

    [MenuItem("Tools/UnityPB/Fit Hitboxes To Selected Character")]
    private static void FitSelected()
    {
        GameObject go = Selection.activeGameObject;
        Animator animator = go != null ? go.GetComponentInChildren<Animator>(true) : null;
        if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
        {
            Debug.LogError("Fit Hitboxes: select a character whose Animator has a humanoid Avatar.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(animator.gameObject, "Fit Hitboxes");
        int made = Fit(animator.transform, BoneLookup(animator), 9);
        Debug.Log($"Fit Hitboxes: {made} hitboxes on {animator.name}.", animator);
    }

    /// Finds bones through the Animator, falling back to the Avatar's own
    /// name mapping when the Animator has not been initialised (in edit mode,
    /// on an inactive object, or in a prefab being built).
    public static Func<HumanBodyBones, Transform> BoneLookup(Animator animator)
    {
        Dictionary<string, string> byHumanName = new Dictionary<string, string>();
        if (animator.avatar != null)
            foreach (HumanBone bone in animator.avatar.humanDescription.human)
                byHumanName[bone.humanName] = bone.boneName;

        Transform[] all = animator.GetComponentsInChildren<Transform>(true);

        return role =>
        {
            Transform found = null;
            try { found = animator.GetBoneTransform(role); }
            catch (Exception) { /* not initialised; fall back below */ }
            if (found != null)
                return found;

            string humanName = HumanTrait.BoneName[(int)role];
            if (!byHumanName.TryGetValue(humanName, out string boneName))
                return null;
            foreach (Transform t in all)
                if (t.name == boneName)
                    return t;
            return null;
        };
    }

    /// Removes any hitboxes this made before, then fits a fresh set.
    /// Returns how many it made.
    public static int Fit(Transform modelRoot, Func<HumanBodyBones, Transform> bone, int hitboxLayer)
    {
        Clear(modelRoot);

        Transform hips = bone(HumanBodyBones.Hips);
        Transform spine = bone(HumanBodyBones.Spine);
        Transform chest = bone(HumanBodyBones.Chest);
        Transform neck = bone(HumanBodyBones.Neck);
        Transform head = bone(HumanBodyBones.Head);
        if (hips == null || spine == null || head == null)
        {
            Debug.LogError($"Fit Hitboxes: {modelRoot.name} is missing its hips, spine or head bone.", modelRoot);
            return 0;
        }

        Vector3 up = modelRoot.up;
        Vector3 forward = modelRoot.forward;
        fitForward = forward;
        float feet = modelRoot.position.y;
        float scale = Mathf.Max(0.2f, (head.position.y - feet) / ReferenceHeight);

        int made = 0;
        Transform upperTorso = chest != null ? chest : spine;
        Vector3 neckPos = neck != null ? neck.position : Vector3.Lerp(upperTorso.position, head.position, 0.6f);

        // Torso: pelvis, belly, chest. Three boxes rather than one so the
        // spine can bend under them.
        made += Box(hips, HitZone.Torso, "Pelvis", hips.position - up * 0.12f * scale, spine.position, forward, new Vector2(0.34f, 0.22f) * scale, hitboxLayer);
        if (chest != null)
            made += Box(spine, HitZone.Torso, "Belly", spine.position, chest.position, forward, new Vector2(0.32f, 0.20f) * scale, hitboxLayer);
        made += Box(upperTorso, HitZone.Torso, "Chest", upperTorso.position, neckPos, forward, new Vector2(0.38f, 0.23f) * scale, hitboxLayer);
        if (neck != null)
            made += Capsule(neck, HitZone.Torso, "Neck", neck.position, head.position, 0.06f * scale, hitboxLayer);

        // Head: a sphere centred a little above the head bone, which sits at
        // the base of the skull on most rigs.
        made += Sphere(head, HitZone.Head, "Head", head.position + up * 0.09f * scale, 0.13f * scale, hitboxLayer);

        foreach (bool left in new[] { true, false })
        {
            Transform upperArm = bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform lowerArm = bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            Transform hand = bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform upperLeg = bone(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform lowerLeg = bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Transform toes = bone(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            string side = left ? "Left " : "Right ";

            if (upperArm != null && lowerArm != null)
                made += Capsule(upperArm, HitZone.Arm, side + "Upper Arm", upperArm.position, lowerArm.position, 0.065f * scale, hitboxLayer);
            if (lowerArm != null && hand != null)
            {
                made += Capsule(lowerArm, HitZone.Arm, side + "Forearm", lowerArm.position, hand.position, 0.055f * scale, hitboxLayer);
                Vector3 along = (hand.position - lowerArm.position).normalized;
                made += Sphere(hand, HitZone.Arm, side + "Hand", hand.position + along * 0.08f * scale, 0.065f * scale, hitboxLayer);
            }

            if (upperLeg != null && lowerLeg != null)
                made += Capsule(upperLeg, HitZone.Legs, side + "Thigh", upperLeg.position, lowerLeg.position, 0.09f * scale, hitboxLayer);
            if (lowerLeg != null && foot != null)
                made += Capsule(lowerLeg, HitZone.Legs, side + "Shin", lowerLeg.position, foot.position, 0.07f * scale, hitboxLayer);
            if (foot != null)
            {
                Vector3 tip = toes != null
                    ? toes.position + forward * 0.06f * scale
                    : foot.position + forward * 0.18f * scale;
                tip.y = foot.position.y - 0.02f * scale;
                made += Capsule(foot, HitZone.Legs, side + "Foot", foot.position, tip, 0.055f * scale, hitboxLayer);
            }
        }

        return made;
    }

    public static void Clear(Transform modelRoot)
    {
        List<GameObject> old = new List<GameObject>();
        foreach (Hitbox hitbox in modelRoot.GetComponentsInChildren<Hitbox>(true))
            if (hitbox.name.StartsWith(Prefix, StringComparison.Ordinal))
                old.Add(hitbox.gameObject);
        foreach (GameObject go in old)
            UnityEngine.Object.DestroyImmediate(go);
    }

    // ------------------------------------------------------------ shapes

    private static int Box(Transform bone, HitZone zone, string label, Vector3 from, Vector3 to, Vector3 forwardHint, Vector2 widthDepth, int layer)
    {
        GameObject go = Segment(bone, zone, label, from, to, forwardHint, layer, out float length);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(widthDepth.x, length, widthDepth.y);
        box.center = new Vector3(0f, length * 0.5f, 0f);
        Tag(go, zone);
        return 1;
    }

    private static int Capsule(Transform bone, HitZone zone, string label, Vector3 from, Vector3 to, float radius, int layer)
    {
        GameObject go = Segment(bone, zone, label, from, to, fitForward, layer, out float length);
        CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.radius = radius;
        // Caps overlap the next part by half a radius each way, so a shot at
        // an elbow or knee cannot pass between two parts.
        capsule.height = length + radius;
        capsule.center = new Vector3(0f, length * 0.5f, 0f);
        Tag(go, zone);
        return 1;
    }

    private static int Sphere(Transform bone, HitZone zone, string label, Vector3 centre, float radius, int layer)
    {
        GameObject go = Make(bone, zone, label, layer);
        go.transform.position = centre;
        go.AddComponent<SphereCollider>().radius = radius;
        Tag(go, zone);
        return 1;
    }

    /// A child of the bone at `from`, with its local +Y pointing at `to` and
    /// its +Z as close to `forwardHint` as that allows.
    private static GameObject Segment(Transform bone, HitZone zone, string label, Vector3 from, Vector3 to, Vector3 forwardHint, int layer, out float length)
    {
        GameObject go = Make(bone, zone, label, layer);
        Vector3 along = to - from;
        length = Mathf.Max(0.01f, along.magnitude);
        Vector3 dir = along / length;

        // A foot points forward, so forward is no use as the hint there.
        Vector3 hint = Mathf.Abs(Vector3.Dot(dir, forwardHint)) > 0.7f ? Vector3.up : forwardHint;
        go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.ProjectOnPlane(hint, dir), dir));
        return go;
    }

    private static GameObject Make(Transform bone, HitZone zone, string label, int layer)
    {
        GameObject go = new GameObject(Prefix + label);
        go.layer = layer;
        go.transform.SetParent(bone, false);

        // First among the bone's children, so a depth-first gather — which is
        // how Combatant collects hitboxes, and the order BotVision tries them
        // in — reaches the torso before the head. Bots aimed at the torso
        // before this and still do; head-first would quietly make every bot a
        // headshot machine.
        go.transform.SetAsFirstSibling();
        return go;
    }

    /// After the collider, because Hitbox requires one and would otherwise
    /// try to add its own.
    private static void Tag(GameObject go, HitZone zone)
    {
        SerializedObject so = new SerializedObject(go.AddComponent<Hitbox>());
        so.FindProperty("zone").intValue = (int)zone;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
