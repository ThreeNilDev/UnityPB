using UnityEngine;

/*
 * A plate you shoot to work the range: set the target's distance, or clear
 * the tally.
 *
 * Why shooting it rather than clicking it. Mouse look captures the cursor
 * while you play, and a captured cursor cannot press a button — that is the
 * bug that left NetworkArena's LEAVE button unclickable for a fortnight, and
 * it would apply identically to a world-space canvas in here. A plate needs
 * no input code at all: it is an IHittable, the weapon already knows how to
 * hit those, and it behaves the same on a phone as on a desktop because the
 * trigger is the trigger on both.
 *
 * The plates sit on the side wall at the firing line, deliberately out of the
 * downrange line of fire, so working the range is a thing you turn and do
 * rather than something a stray shot does for you.
 */
[RequireComponent(typeof(Collider))]
public class RangePlate : MonoBehaviour, IHittable
{
    public enum Action { SetDistance, ResetTally, Stand }

    [SerializeField]
    private ShootingRange range;

    [SerializeField]
    private TargetDummy dummy;

    [SerializeField]
    private Action action = Action.SetDistance;

    [Tooltip("For SetDistance: how far down the lane this plate sends the target.")]
    [SerializeField]
    private float metres = 10f;

    [Tooltip("How long the plate lights up when struck.")]
    [SerializeField]
    private float flashFor = 0.25f;

    [SerializeField]
    private Color flashColour = new Color(0.98f, 0.76f, 0.26f);

    private Renderer plate;
    private MaterialPropertyBlock block;
    private Color rest;
    private float lit;

    private void Awake()
    {
        plate = GetComponent<Renderer>();
        if (plate == null)
            return;

        block = new MaterialPropertyBlock();
        rest = plate.sharedMaterial != null ? plate.sharedMaterial.color : Color.white;
    }

    public void TakeHit(PaintballHit hit)
    {
        switch (action)
        {
            case Action.SetDistance:
                if (range != null)
                    range.SetDistance(metres);
                break;
            case Action.ResetTally:
                if (dummy != null)
                    dummy.ResetTally();
                break;
            case Action.Stand:
                if (dummy != null)
                    dummy.Stand();
                break;
        }

        lit = flashFor;
        Tint(flashColour);
    }

    private void Update()
    {
        if (lit <= 0f)
            return;

        lit -= Time.deltaTime;
        if (lit <= 0f)
            Tint(rest);
    }

    /// A property block rather than a material instance: every plate shares
    /// one material, and touching .material would clone it per plate and leak
    /// one per plate for the session.
    private void Tint(Color colour)
    {
        if (plate == null)
            return;

        plate.GetPropertyBlock(block);
        block.SetColor("_Color", colour);
        plate.SetPropertyBlock(block);
    }
}
