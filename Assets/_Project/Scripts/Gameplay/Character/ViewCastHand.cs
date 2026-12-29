using UnityEngine;

/*
 * The hand you throw out when you cast, seen from your own eyes.
 *
 * Chris, after going back to the original on 2026-12-29: "it only looks like
 * that with the sword, when first person it does a hand animation". Shadowrun
 * drops to third person for the katana; a teleport cast in first person stays
 * in first person and plays a gesture with the off hand, with the weapon still
 * in the other one. Our blink pulled the camera back for every cast, which was
 * the wrong half of that -- see ViewPerspective, where onBlink is off now.
 *
 * So this is what replaces it: nothing moves the camera, the off hand comes
 * across the view, splays, and goes. The whole thing is a third of a second,
 * because it is a confirmation that the press landed and not a performance.
 *
 * Presentation only. It reads the loadout's cast counter and writes nothing
 * back, exactly like AbilityEffects and BodyDissolve, and the game is
 * identical without it.
 *
 * It fires for magic and not for tech. A spell is the thing you do with your
 * hands; Wired Reflexes is a wire in your spine, and it already says so with
 * the view opening up and the edges going dark. If that turns out to be too
 * fine a distinction in play, the fix is one comparison here.
 *
 * **It hides itself by deactivating, not by disabling renderers**, and that
 * matters. ViewPerspective owns `enabled` on every renderer in the
 * first-person view -- that is how the gun arm disappears when the camera
 * pulls back. If this switched the same flag the two would fight, and the
 * loser would be a hand left hanging in mid-air in third person. Deactivating
 * the root composes instead: in third person the renderers are off, so a cast
 * shows nothing; in first person they are on, so it shows.
 *
 * Local transforms only, so it needs no execution order. Everything it writes
 * is relative to the camera pivot, which whoever owns the pivot has already
 * placed by the time anything is drawn.
 */
public class ViewCastHand : MonoBehaviour
{
    [Tooltip("The cast counter to watch. Found beside this component if left empty.")]
    [SerializeField]
    private AbilityLoadout loadout;

    [Tooltip("The hand's root, under the camera pivot. Deactivated between casts, which is the whole of how it hides.")]
    [SerializeField, Required]
    private Transform hand;

    [Tooltip("Optional, and the thing that keeps this off everybody else. Over the wire the hand is on the prefab, so it is on every body in the session including the ones this machine only watches -- and a proxy throwing a hand out of its own forehead is the worst version of this. NetPlayer leaves the camera disabled on a body that is not yours, which is the same test ViewPerspective uses to decide whether to do any work at all.")]
    [SerializeField]
    private Camera view;

    [Tooltip("Optional. The hand's own dissolve, started as the gesture starts so the hand assembles itself on the way up. Chris: \"can we not see the hand disolve when he holds it up?\" -- in first person your own body is shadows-only, so this is the only place you ever see your own. It is a BodyDissolve with no loadout of its own, driven from here, because the hand's timing is the gesture's and not the cast's.")]
    [SerializeField]
    private BodyDissolve dissolve;

    [Tooltip("The knuckles, one per finger. Rotated from curled to splayed as the hand goes out. Optional: without them the hand still travels, it just does not open.")]
    [SerializeField]
    private Transform[] knuckles;

    [Header("Where it goes")]
    [Tooltip("Where the hand sits at the start of the gesture, in the pivot's space. Low and back, just out of the bottom of the view.")]
    [SerializeField]
    private Vector3 restPosition = new Vector3(-0.17f, -0.26f, 0.12f);

    [Tooltip("Where it reaches, in the pivot's space. Across the middle of the view and well in front of the near clip plane.")]
    [SerializeField]
    private Vector3 castPosition = new Vector3(-0.1f, -0.1f, 0.42f);

    [Tooltip("How the hand is held at the start, in degrees. Angled down and in, as if it were by your side.")]
    [SerializeField]
    private Vector3 restRotation = new Vector3(55f, 25f, 0f);

    [Tooltip("How it is held at full reach, in degrees. Palm out, toward where you are going.")]
    [SerializeField]
    private Vector3 castRotation = new Vector3(-8f, 8f, 0f);

    [Tooltip("How far the fingers are curled in at rest, in degrees. They open to nothing at full reach, which is the splay in the original.")]
    [SerializeField]
    private float curl = 70f;

    [Header("Timing")]
    [Tooltip("Seconds to throw the hand out. Fast: this is a reflex, and anything slower reads as reaching for something.")]
    [SerializeField]
    private float throwOut = 0.07f;

    [Tooltip("Seconds held at full reach.")]
    [SerializeField]
    private float hold = 0.09f;

    [Tooltip("Seconds to bring it back. Slower than it went out, so the gesture has a shape rather than snapping both ways.")]
    [SerializeField]
    private float pullBack = 0.17f;

    /// Seconds into the gesture, or past the end when nothing is running.
    private float age = Mathf.Infinity;
    private int seenCasts;

    private float Length => throwOut + hold + pullBack;

    private void Awake()
    {
        if (loadout == null)
            loadout = GetComponent<AbilityLoadout>();
    }

    private void OnEnable()
    {
        // Where the counter already is, so joining a session somebody has been
        // playing in does not open with a hand in your face.
        if (loadout != null)
            seenCasts = loadout.Activations;

        age = Mathf.Infinity;
        Rest();
    }

    private void OnDisable() => Rest();

    private void LateUpdate()
    {
        // Somebody else's body. Not this machine's hand to throw.
        if (view != null && !view.enabled)
        {
            Rest();
            return;
        }

        Watch();

        if (age >= Length)
        {
            Rest();
            return;
        }

        age += Time.deltaTime;

        if (hand == null)
            return;

        hand.gameObject.SetActive(true);
        Place(Reach(age));
    }

    /// The counter is watched rather than subscribed to, for the reason
    /// AbilityEffects gives: over the wire it is a [Networked] int, and a
    /// client that missed the tick still sees the number move.
    private void Watch()
    {
        if (loadout == null)
            return;

        int casts = loadout.Activations;
        if (casts == seenCasts)
            return;

        seenCasts = casts;

        if (loadout.LastActivatedKind != AbilityKind.Magic)
            return;

        age = 0f;

        // Started here rather than letting the dissolve watch the loadout
        // itself, so the two can never disagree about whether this cast was
        // one the hand comes out for.
        if (dissolve != null)
            dissolve.Play();
    }

    /// 0 at the hip, 1 at full reach.
    ///
    /// Out on a cubic ease so it arrives rather than stopping dead, back on a
    /// plain curve because a hand being lowered is not the interesting half.
    private float Reach(float t)
    {
        if (t < throwOut)
        {
            float k = throwOut > 0.0001f ? t / throwOut : 1f;
            float inverse = 1f - k;
            return 1f - inverse * inverse * inverse;
        }

        t -= throwOut;
        if (t < hold)
            return 1f;

        t -= hold;
        float back = pullBack > 0.0001f ? t / pullBack : 1f;
        return Mathf.Clamp01(1f - back * back);
    }

    private void Place(float reach)
    {
        hand.localPosition = Vector3.Lerp(restPosition, castPosition, reach);
        hand.localRotation = Quaternion.Slerp(
            Quaternion.Euler(restRotation), Quaternion.Euler(castRotation), reach);

        if (knuckles == null)
            return;

        // Curled at the hip and open at full reach. One angle for all of them:
        // the fingers differ by where they are on the palm, not by how far
        // they bend, and five separate curves would be five numbers to tune
        // for something on screen for a fifth of a second.
        Quaternion bend = Quaternion.Euler(curl * (1f - reach), 0f, 0f);
        for (int i = 0; i < knuckles.Length; i++)
            if (knuckles[i] != null)
                knuckles[i].localRotation = bend;
    }

    /// Out of the way, and out of the renderer's hands entirely.
    private void Rest()
    {
        if (hand != null && hand.gameObject.activeSelf)
            hand.gameObject.SetActive(false);
    }
}
