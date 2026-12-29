using UnityEngine;

/*
 * Draws a body's hitboxes, coloured by zone, so you can see the shape that
 * can actually be shot.
 *
 * Debug-only and it earns its place: the visible body and the hittable body
 * are not the same shape, and nothing in the game said so. A standing body is
 * drawn as a capsule 0.7 m across in both directions, while the torso hitbox
 * inside it is a box 0.6 m wide and **0.4 m deep**. Shot from the front that
 * costs you 0.05 m each side; shot from the flank it costs 0.15 m each side,
 * which is nearly half the width you can see. So a shot can pass through the
 * silhouette and hit nothing, and from behind the gun that is
 * indistinguishable from the netcode losing it.
 *
 * Which is the point of drawing it rather than reasoning about it. Turn it on
 * and the margin is on screen.
 *
 * It reads the colliders rather than being told their sizes, so it cannot
 * drift out of step with them -- the one failure mode that would make a
 * debug view worse than none at all.
 *
 * Transparent, so the silhouette stays visible behind it. That is the whole
 * comparison: an opaque box would answer "where are the hitboxes" and not
 * "how much of what I can see can I hit".
 */
public class HitboxView : MonoBehaviour
{
    [Tooltip("Off hides every mark without destroying anything, so it can be ticked live in the Hierarchy.")]
    [SerializeField] private bool visible = true;

    [Tooltip("Ignore the global Hit Zones option and always draw. For the range room's dummy, which exists to answer 'how much of what I can see can I hit' and would be pointless with its zones off.")]
    [SerializeField] private bool alwaysOn;

    [SerializeField] private Color headColour = new Color(1f, 0.25f, 0.25f, 0.38f);
    [SerializeField] private Color torsoColour = new Color(1f, 0.72f, 0.2f, 0.3f);
    [SerializeField] private Color legColour = new Color(0.35f, 0.65f, 1f, 0.3f);
    [SerializeField] private Color armColour = new Color(0.4f, 0.9f, 0.5f, 0.3f);

    private const string MaterialName = "HitZoneView";

    /// Built once and kept, because toggling has to be free: this is a thing
    /// you flick on and off while looking at something.
    private GameObject[] marks;

    /// OnEnable rather than Start, and Build guards itself, because the
    /// component gets switched off by something that runs at an undefined
    /// point relative to Start -- NetPlayer disables it on your own body
    /// during Spawned. Hanging the marks off Start meant that whether your
    /// own zones appeared depended on which of the two happened to go first.
    private void OnEnable()
    {
        Build();
        Apply();

        // So a menu toggled mid-game takes effect on bodies already standing
        // there, which is the only way this is any use: you flick it on while
        // looking at the thing you are unsure about.
        DebugOptions.Changed += Apply;
    }

    private void OnDisable()
    {
        DebugOptions.Changed -= Apply;
        Apply();
    }

    private void OnValidate()
    {
        if (marks != null)
            Apply();
    }

    /// One mark per hitbox, as a child of the hitbox itself -- so it follows
    /// the collider wherever that goes, including a stance set being switched
    /// on or off, with nothing to keep in step per frame.
    ///
    /// Inactive hitboxes are included (TestArena's crouched and prone sets
    /// start that way) and their marks are inactive with them, which is
    /// exactly right: what is drawn is what is currently shootable.
    private void Build()
    {
        if (marks != null)
            return;

        Hitbox[] boxes = GetComponentsInChildren<Hitbox>(true);
        marks = new GameObject[boxes.Length];

        for (int i = 0; i < boxes.Length; i++)
        {
            marks[i] = Mark(boxes[i]);
        }
    }

    private GameObject Mark(Hitbox hitbox)
    {
        Collider collider = hitbox.GetComponent<Collider>();
        if (collider == null)
            return null;

        PrimitiveType shape;
        Vector3 scale;
        Vector3 offset;

        switch (collider)
        {
            case BoxCollider box:
                shape = PrimitiveType.Cube;
                scale = box.size;
                offset = box.center;
                break;

            case SphereCollider sphere:
                shape = PrimitiveType.Sphere;
                scale = Vector3.one * sphere.radius * 2f;
                offset = sphere.center;
                break;

            case CapsuleCollider capsule:
                // Unity's capsule mesh is 2 m tall and 1 m across at scale 1,
                // and a CapsuleCollider's height is the whole thing including
                // the caps -- so the mesh scales by height/2, not by height.
                shape = PrimitiveType.Capsule;
                scale = new Vector3(capsule.radius * 2f, capsule.height * 0.5f, capsule.radius * 2f);
                offset = capsule.center;
                break;

            default:
                return null;
        }

        GameObject mark = GameObject.CreatePrimitive(shape);
        mark.name = "Zone View";

        // DestroyImmediate, and this is not a style choice.
        //
        // CreatePrimitive always brings a collider, and Destroy only queues
        // one for the end of the frame -- so for the rest of that frame the
        // zone view is a solid collider on layer 0, which is in the weapon's
        // hitLayers. A shot in that frame stops on the debug view instead of
        // reaching the hitbox underneath it: a debug aid that breaks the
        // thing it is there to show, for exactly one frame, which is the
        // worst length of time for a bug to last.
        //
        // NetMarker's own collider check caught this, on its first Render, in
        // the frame the window is open. That is the check doing its job --
        // and the reason the window has to be closed rather than the warning
        // silenced.
        DestroyImmediate(mark.GetComponent<Collider>());

        // On the body's own layer rather than Default. Nothing hangs off this
        // now that the collider is gone, but a renderer that stays visible
        // when a camera culls the body it belongs to is a confusing thing to
        // leave lying around.
        mark.layer = gameObject.layer;

        mark.transform.SetParent(hitbox.transform, false);
        mark.transform.localPosition = offset;
        mark.transform.localScale = scale;

        mark.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(hitbox.Zone);
        return mark;
    }

    private void Apply()
    {
        if (marks == null)
            return;

        // Three things have to agree before a mark is drawn.
        //
        //   visible    the per-body tick, for the Hierarchy.
        //   enabled    NetPlayer switches the component off on your own body,
        //              and that has to hide the marks too.
        //   the option the global one, off by default, which is what stops a
        //              build from drawing every player as a stack of boxes.
        //              alwaysOn opts out of it, for the range dummy.
        bool show = visible && enabled && (alwaysOn || DebugOptions.ShowHitZones);

        foreach (GameObject mark in marks)
        {
            if (mark != null)
                mark.SetActive(show);
        }
    }

    private Color ColourFor(HitZone zone)
    {
        switch (zone)
        {
            case HitZone.Head: return headColour;
            case HitZone.Legs: return legColour;
            case HitZone.Arm: return armColour;
            default: return torsoColour;
        }
    }

    /// A material per zone, shared by every mark of that zone, so a body with
    /// nine hitboxes costs four materials rather than nine.
    ///
    /// Copied from a committed material rather than made transparent in code.
    /// Unity strips the shader variants no asset uses out of a build, and
    /// EnableKeyword cannot bring one back: the zones were see-through in the
    /// editor and solid on the phone, hiding the body inside them. The asset
    /// is what keeps the transparent variant in the build, and it sits in
    /// Resources so it ships without every body and builder having to be
    /// wired to it.
    private Material MaterialFor(HitZone zone)
    {
        if (cached == null)
            cached = new Material[4];

        int index = Index(zone);
        if (cached[index] != null)
            return cached[index];

        Material template = Resources.Load<Material>(MaterialName);
        if (template == null)
        {
            Debug.LogError(
                $"{name}: no {MaterialName} material in a Resources folder, so the zone view "
                    + "cannot draw. Restore it, or turn HitboxView off.",
                this);

            enabled = false;
            return null;
        }

        var material = new Material(template);
        material.color = ColourFor(zone);

        cached[index] = material;
        return material;
    }

    private Material[] cached;

    private static int Index(HitZone zone)
    {
        switch (zone)
        {
            case HitZone.Head: return 0;
            case HitZone.Legs: return 1;
            case HitZone.Arm: return 2;
            default: return 3;
        }
    }
}
