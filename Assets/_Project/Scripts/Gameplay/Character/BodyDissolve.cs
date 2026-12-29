using UnityEngine;

/*
 * Makes a body materialise after a teleport -- and, since 2026-12-29, the
 * casting hand too, which is the only way the effect is visible on yourself.
 * Chris: "can we not see the hand disolve when he holds it up?" In first
 * person your own body is shadows-only, so your own dissolve was something
 * only other players ever saw.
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
 * Everything goes through a MaterialPropertyBlock. Bodies share their
 * materials -- one per team colour, not one per player -- so writing to the
 * material would dissolve every body of that colour at once, and assigning to
 * renderer.material in play mode leaks a fresh clone per body per cast.
 *
 * _Origin is why this component exists at all rather than the shader doing it
 * alone. The mannequin is forty-odd primitives parented to bones, each with
 * its own object space, so the shader works in world space minus the body's
 * own origin -- and only something on the body knows where that is. It has to
 * be written every frame of the effect, because the body moves.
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

    [Tooltip("Watched for casts. Optional: left empty, this dissolves nothing on its own and waits to be told by Play. That is how the casting hand uses it -- the hand is only on screen for a third of a second and has to be timed to the gesture rather than to the cast.")]
    [SerializeField]
    private AbilityLoadout loadout;

    [Tooltip("How long the body takes to come back, in seconds. Shorter than the streak's fade, so the body is whole again before the effect marking where it came from has gone.")]
    [SerializeField]
    private float dissolveIn = 0.3f;

    [Tooltip("How gone the body is at the instant it arrives. 1 is invisible. Not quite 1 by default: a body that starts completely absent reads as a spawn, and a teleport should look like the same body arriving rather than a new one being made.")]
    [SerializeField, Range(0f, 1f)]
    private float startAt = 0.92f;

    private Renderer[] renderers;
    private MaterialPropertyBlock block;

    /// Counts down from dissolveIn. Infinity means nothing is running, which
    /// is deliberately not zero: zero is a valid "fully solid" that still
    /// needs one last write to clear the effect.
    private float remaining = Mathf.Infinity;

    private int seenCasts;
    private bool dirty;

    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    private static readonly int OriginId = Shader.PropertyToID("_Origin");

    private void Awake()
    {
        if (body != null)
            renderers = body.GetComponentsInChildren<Renderer>(true);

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

    /// Start the effect now, without waiting to see a cast.
    ///
    /// For something whose timing is not the cast's. ViewCastHand calls it:
    /// the hand has to be whole by the time it is at full reach, which is a
    /// sixth of a second, where a body has the streak's whole fade to
    /// assemble in. Restarting mid-effect is deliberate and correct -- two
    /// casts in quick succession should each put the hand back together, not
    /// leave the second one half-built.
    public void Play() => remaining = dissolveIn;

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
            if (dirty)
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

    private void Write(float dissolve)
    {
        if (renderers == null)
            return;

        block ??= new MaterialPropertyBlock();

        Vector3 o = origin != null ? origin.position : transform.position;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
                continue;

            r.GetPropertyBlock(block);
            block.SetFloat(DissolveId, dissolve);
            block.SetVector(OriginId, new Vector4(o.x, o.y, o.z, 0f));
            r.SetPropertyBlock(block);
        }

        dirty = dissolve > 0f;
    }
}
