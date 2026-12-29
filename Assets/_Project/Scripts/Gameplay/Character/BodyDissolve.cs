using UnityEngine;

/*
 * Makes a body materialise after a teleport.
 *
 * Your own, in first person, is not what you see: this body is shadows-only
 * there. The hand you throw out carries the same effect where you can watch
 * it -- see ViewCastHand, which does its own curve through the same writer.
 *
 * Chris's dissolve, from the price-ceiling project, driven by the thing it was
 * asked for: "the disolve is on all objects when they teleport".
 *
 * There is only a dissolve *in*, and that is not a shortcut. A teleport moves
 * the body between two ticks: by the time anything knows a cast happened the
 * body is already at the far end, so there is no interval in which to dissolve
 * it away at the departure point. Faking one would mean holding the body back,
 * which is a gameplay change made for a visual effect and the wrong trade. The
 * arrival is the half there is time for, and it is the better half anyway --
 * a body assembling itself out of nothing is what sells having been somewhere
 * else, and AbilityEffects' streak and spiral already say where that was.
 *
 * Presentation only. It writes _Dissolve and _Origin on the body's renderers
 * and nothing reads either back. On a material that is not the dissolve shader
 * every write is silently ignored, so this is safe to leave on a body whose
 * material has not been switched over.
 *
 * The writing itself is DissolveWriter's, which this shares with
 * ViewCastHand -- read that file for why it goes through a
 * MaterialPropertyBlock and what _Origin is for. What is left here is the
 * trigger and the curve.
 */
[DefaultExecutionOrder(90)]
public class BodyDissolve : MonoBehaviour
{
    [Tooltip("The body's renderer root. The same object ViewPerspective reveals.")]
    [SerializeField, Required]
    private GameObject body;

    [Tooltip("Where the body's feet are, for the shader's bottom-to-top sweep. The model root on both bodies: CharacterAnimator keeps it on the floor. Falls back to this transform.")]
    [SerializeField]
    private Transform origin;

    [Tooltip("Watched for casts. Without it nothing ever triggers.")]
    [SerializeField, Required]
    private AbilityLoadout loadout;

    [Tooltip("How long the body takes to come back, in seconds. Shorter than the streak's fade, so the body is whole again before the effect marking where it came from has gone.")]
    [SerializeField]
    private float dissolveIn = 0.3f;

    [Tooltip("How gone the body is at the instant it arrives. 1 is invisible. Not quite 1 by default: a body that starts completely absent reads as a spawn, and a teleport should look like the same body arriving rather than a new one being made.")]
    [SerializeField, Range(0f, 1f)]
    private float startAt = 0.92f;

    private DissolveWriter writer;

    /// Counts down from dissolveIn. Infinity means nothing is running, which
    /// is deliberately not zero: zero is a valid "fully solid" that still
    /// needs one last write to clear the effect.
    private float remaining = Mathf.Infinity;

    private int seenCasts;

    private void Awake()
    {
        writer = new DissolveWriter(body);

        if (origin == null)
            origin = transform;
    }

    private void Start()
    {
        if (loadout != null)
            seenCasts = loadout.Activations;
    }

    private void OnDisable()
    {
        // Solid again, or a body switched off mid-effect comes back as a
        // half-dissolved corpse and stays that way.
        remaining = Mathf.Infinity;
        Write(0f);
    }

    private void LateUpdate()
    {
        if (loadout == null)
            return;

        int casts = loadout.Activations;
        if (casts != seenCasts)
        {
            seenCasts = casts;

            AbilityData cast = loadout.Slot(loadout.LastActivatedSlot);
            if (cast != null && cast.Look == AbilityLook.Blink)
                remaining = dissolveIn;
        }

        if (remaining >= Mathf.Infinity)
        {
            // One last write after an effect ends, then stop touching the
            // renderers every frame for the rest of the round.
            if (writer != null && writer.Dirty)
                Write(0f);

            return;
        }

        remaining -= Time.deltaTime;

        if (remaining <= 0f)
        {
            remaining = Mathf.Infinity;
            Write(0f);
            return;
        }

        // Fully gone at the moment of arrival, solid by the end. Squared, so
        // most of the body is back quickly and the last wisps linger -- the
        // other way round reads as the body being slow to arrive.
        float t = 1f - remaining / Mathf.Max(0.0001f, dissolveIn);
        Write(startAt * (1f - t) * (1f - t));
    }

    private void Write(float dissolve) =>
        writer?.Write(origin != null ? origin.position : transform.position, dissolve);
}
