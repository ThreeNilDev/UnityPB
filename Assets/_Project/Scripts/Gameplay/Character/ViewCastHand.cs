using UnityEngine;

/*
 * The hand you hold up when you cast, seen from your own eyes.
 *
 * Chris, after going back to the original on 2026-12-29: "it only looks like
 * that with the sword, when first person it does a hand animation". Shadowrun
 * drops to third person for the katana; a teleport cast in first person stays
 * in first person and plays a gesture with the off hand, with the weapon still
 * in the other one. Our blink pulled the camera back for every cast, which was
 * the wrong half of that -- see ViewPerspective, where onBlink is off now.
 *
 * It is also the only place you ever see the dissolve on yourself. In first
 * person your own body is shadows-only, so the body's own dissolve is
 * something only other players ever watch happen to you. At arm's length the
 * burning edge and the sparkles are actually legible, where a whole body
 * across the room is mostly silhouette.
 *
 * **It is the off hand**: it comes up on the left of the view while the gun
 * arm keeps the right. That much took two goes -- it was built on the right,
 * which looked fine on its own and was wrong the moment it rested on the gun,
 * because then both hands were on one arm. Chris, 2026-12-29: "The right hand
 * is on the gun, i expect the left hand to look like this at the end of the
 * movement, starting from it also being on the gun as well".
 *
 * **The thumb is on the viewer's left, which is strictly a right hand's
 * silhouette, and that is deliberate.** Chris has drawn the gesture twice and
 * the thumb is on the left in both. He is the one looking at it; see
 * CharacterBuilder.MakeCastHand, where the one bool that flips it lives.
 *
 * **The palm faces you because the pitch is positive, and it was negative for
 * as long as the hand existed.** The back of the glove is a slab at +y, so the
 * palm is -y, and -82 degrees about X turns the BACK of the hand to the camera
 * -- which is what made it read as a salute rather than as a spell. Chris:
 * "it looks like he is doing a roman salute". The sign is worth working out
 * rather than guessing: about X, local -y goes to z' = -sin(theta), and the
 * camera is down -z, so the palm needs theta positive. **A flat slab shows no
 * sign of being back-to-front, which is why this survived three rounds of
 * feedback about the hand.**
 *
 * **It rests on the weapon**, and the gesture starts from there. Chris, with
 * a reference frame of the original: "here is a reference how the hand
 * movement, it starts from both hands on the pistol". So the beats are a hand
 * leaving a grip and coming back to it, not a hand appearing and vanishing --
 * and in the meantime the first-person view is a hand holding a gun rather
 * than a gun floating on its own. `restOnWeapon` turns that off for a body
 * with no weapon viewmodel to rest on, which is the networked one.
 *
 * **Five beats, in this order**, which is Chris's: "starting the teleport
 * should show the hand, after you see the palm of the hand it should disolve
 * then teleport, you could see the hand going back to normal for the reverse
 * disolve".
 *
 *   raise    off the grip, up into view, turning its palm toward you
 *   show     held still, so there is a moment where it is just a hand
 *   fade     it burns away to nothing
 *   return   it burns back, the same dissolve run backwards
 *   lower    it goes back to the grip, solid again
 *
 * `raise` is the number that was wrong first time round. At 0.08 s it is four
 * frames at sixty, and a quarter turn in four frames is a cut rather than a
 * movement -- Chris: "The hand isnt rotating". It was rotating; there was
 * simply nothing to see. Most of what makes the gesture read is the distance
 * between restRotation and castRotation, and that needs time to cross.
 *
 * **One thing in that list is a lie and it is worth knowing which.** The
 * teleport does not happen between `fade` and `return`; it has already
 * happened, on the tick the press landed, before any of this started. Putting
 * it where Chris describes would mean the cast *waiting* for the gesture,
 * which is a rule change in the simulation and not a thing presentation can
 * do on its own. The gesture is built so that the beat is there to drop a
 * cast time into if that is ever wanted.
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
 * The transform writes are all local and would not care when they ran. The
 * dissolve write does: _Origin is a world *position*, and the hand hangs off
 * the camera pivot, which PlayerLook and NetPlayer move in their own
 * LateUpdate at the default order. Read a frame too early it is last frame's
 * pivot, and the noise pattern crawls across the hand whenever you turn. So
 * this sits at 90 beside BodyDissolve, and for the same reason.
 */
[DefaultExecutionOrder(90)]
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

    [Tooltip("The knuckles, one per finger. Rotated from curled to splayed as the hand comes up. Optional: without them the hand still travels, it just does not open.")]
    [SerializeField]
    private Transform[] knuckles;

    [Header("Where it goes")]
    [Tooltip("Where the LEFT hand rests, in the pivot's space: wrapped round the grip under the right, supporting it. Chris, with a reference frame of the original: \"here is a reference how the hand movement, it starts from both hands on the pistol\". The gun arm is at (0.25, -0.2, 0.3), so this sits just inboard and under it -- the support hand goes to the weapon, not to its own side of the screen.")]
    [SerializeField]
    private Vector3 restPosition = new Vector3(0.21f, -0.25f, 0.43f);

    [Tooltip("Where it is held, in the pivot's space. Up into the view, so the travel from the grip is a clear sweep rather than a nudge. LEFT of centre, and by the same margin it used to be right of it: Chris asked for it off centre when he thought it was the right hand -- \"it should be a bit further right as it felt a bit central\" -- and then found the mistake underneath that, which is that the right hand is the one on the gun. So it is the same distance from the middle, on the other side.")]
    [SerializeField]
    private Vector3 castPosition = new Vector3(-0.15f, -0.04f, 0.3f);

    [Tooltip("How the hand is held at rest, in degrees: rolled onto its side with the fingers forward, wrapped round the grip. Mirrored from the right hand's version, because a support hand comes at the grip from its own side -- a mirror about the pivot's YZ plane negates the yaw and the roll and leaves the pitch alone.")]
    [SerializeField]
    private Vector3 restRotation = new Vector3(6f, 58f, 28f);

    [Tooltip("How it is held while you look at it, in degrees: palm toward you, fingers up. THE ROLL IS NOT DECORATION. One X rotation cannot do both, because fingers (+z) and palm (-y) ride the same sine: pitch so the fingers go up and the palm necessarily faces away. The second half is a 180 roll about the hand's own axis, which is exactly what your forearm does when you turn your palm to somebody -- supination. -82 alone showed the back of the hand and read as a salute; +82 alone put the fingers on the floor. Check a sign here against Quaternion.Euler(90,0,0), which pitches a nose DOWN, rather than against intuition.")]
    [SerializeField]
    private Vector3 castRotation = new Vector3(-82f, 12f, 188f);

    [Tooltip("How far the fingers are curled in at rest, in degrees -- they are round a pistol grip.")]
    [SerializeField]
    private float curl = 78f;

    [Tooltip("How far they are still curled once the hand is open, in degrees. Not zero: dead straight fingers are a garden fork, and a hand thrown open still has some bend left in it. The fan across them is built into the knuckles themselves -- see CharacterBuilder.")]
    [SerializeField]
    private float openCurl = 9f;

    [Tooltip("Whether the hand sits on the weapon when nothing is being cast, instead of being out of sight. On, because that is where the original starts from and a hand that pops into existence at the grip is a worse first frame than one that was already there. Switch it off for a view with no hand in it at all.")]
    [SerializeField]
    private bool restOnWeapon = true;

    [Header("Timing")]
    [Tooltip("Seconds to bring the hand up off the weapon. Chris, on the first version: \"The hand isnt rotating\" -- it was 0.08, which at sixty frames is four frames, and a quarter turn in four frames is a cut rather than a movement. This is the number that was wrong.")]
    [SerializeField]
    private float raise = 0.17f;

    [Tooltip("Seconds held still, solid, before anything happens to it. This is the beat Chris asked for -- \"after you see the palm of the hand\" -- and without it the dissolve starts before the eye has found the hand at all.")]
    [SerializeField]
    private float show = 0.1f;

    [Tooltip("Seconds to burn away to nothing.")]
    [SerializeField]
    private float fade = 0.12f;

    [Tooltip("Seconds fully gone, between the two halves of the dissolve. Short, but not nothing: it is what makes them read as out and back rather than as one flicker. This is also where a cast time would put the teleport, if the cast is ever made to wait.")]
    [SerializeField]
    private float gone = 0.04f;

    [Tooltip("Seconds to burn back -- the reverse dissolve. Longer than the fade, because a thing assembling is worth more time than a thing leaving.")]
    [SerializeField]
    private float returning = 0.15f;

    [Tooltip("Seconds to lower it out of view, solid. Slower than it came up, so the gesture has a shape rather than snapping both ways.")]
    [SerializeField]
    private float lower = 0.14f;

    /// Seconds into the gesture, or past the end when nothing is running.
    private float age = Mathf.Infinity;
    private int seenCasts;

    private DissolveWriter writer;

    /// Each knuckle's rotation as the builder left it: the fan that spreads
    /// the fingers apart. Captured once, because Place writes over the
    /// knuckles every frame and would otherwise lose it.
    private Quaternion[] built;

    private float Length => raise + show + fade + gone + returning + lower;

    private void Awake()
    {
        if (loadout == null)
            loadout = GetComponent<AbilityLoadout>();

        if (hand != null)
            writer = new DissolveWriter(hand.gameObject);

        // Before anything poses them. OnEnable runs after this and goes
        // straight to the rest pose, which writes every knuckle.
        built = new Quaternion[knuckles != null ? knuckles.Length : 0];
        for (int i = 0; i < built.Length; i++)
            built[i] = knuckles[i] != null ? knuckles[i].localRotation : Quaternion.identity;
    }

    private void OnEnable()
    {
        // Where the counter already is, so joining a session somebody has been
        // playing in does not open with a hand in your face.
        if (loadout != null)
            seenCasts = loadout.Activations;

        age = Mathf.Infinity;
        Idle();
    }

    private void OnDisable() => Hide();

    private void LateUpdate()
    {
        // Somebody else's body. Not this machine's hand to throw -- and not
        // one to leave resting on a weapon it has not got, either, which is
        // why this hides outright rather than going to the rest pose.
        if (view != null && !view.enabled)
        {
            Hide();
            return;
        }

        Watch();

        if (age >= Length)
        {
            Idle();
            return;
        }

        age += Time.deltaTime;

        if (hand == null)
            return;

        hand.gameObject.SetActive(true);
        Place(Reach(age));

        // Last, and after Place: _Origin is a world position, so the hand has
        // to be where it is going to be before it is read.
        writer?.Write(hand.position, Dissolve(age));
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

        if (loadout.LastActivatedKind == AbilityKind.Magic)
            age = 0f;
    }

    /// 0 by your side, 1 held up in front of you.
    ///
    /// It reaches 1 before the dissolve starts and stays there until the
    /// dissolve has finished, so the hand is still while it is burning. A hand
    /// that moved through the effect would read as two things happening rather
    /// than one thing happening to it.
    ///
    /// Up on a cubic ease so it arrives rather than stopping dead; down on a
    /// plain curve, because a hand being lowered is not the interesting half.
    private float Reach(float t)
    {
        if (t < raise)
        {
            float k = raise > 0.0001f ? t / raise : 1f;
            float inverse = 1f - k;
            return 1f - inverse * inverse * inverse;
        }

        float untilLower = raise + show + fade + gone + returning;
        if (t < untilLower)
            return 1f;

        float k2 = lower > 0.0001f ? (t - untilLower) / lower : 1f;
        return Mathf.Clamp01(1f - k2 * k2);
    }

    /// 0 solid, 1 gone.
    ///
    /// Out and back, which is the whole of what Chris asked for and the
    /// opposite of what a body does. A body only ever dissolves *in*, because
    /// a teleport moves it between two ticks and there is no interval to
    /// dissolve away in -- see BodyDissolve. The hand has an interval, because
    /// the hand is not where the body is going.
    private float Dissolve(float t)
    {
        t -= raise + show;
        if (t <= 0f)
            return 0f;

        if (t < fade)
            return fade > 0.0001f ? t / fade : 1f;

        t -= fade;
        if (t < gone)
            return 1f;

        t -= gone;
        if (t < returning)
            return returning > 0.0001f ? 1f - t / returning : 0f;

        return 0f;
    }

    private void Place(float reach)
    {
        hand.localPosition = Vector3.Lerp(restPosition, castPosition, reach);
        hand.localRotation = Quaternion.Slerp(
            Quaternion.Euler(restRotation), Quaternion.Euler(castRotation), reach);

        if (knuckles == null)
            return;

        // Curled by your side and open once it is up. One angle for all of
        // them: the fingers differ by where they are on the palm, not by how
        // far they bend, and five separate curves would be five numbers to
        // tune for something on screen for half a second.
        //
        // Composed onto the rotation each knuckle was BUILT with, which is
        // the fan that spreads the fingers apart. Assigning a bare Euler
        // here, as this used to, threw that away on the first frame and left
        // four parallel sticks. The built rotation goes first, so the bend is
        // about the finger's own axis after it has been fanned.
        Quaternion bend = Quaternion.Euler(Mathf.Lerp(curl, openCurl, reach), 0f, 0f);
        for (int i = 0; i < knuckles.Length; i++)
            if (knuckles[i] != null)
                knuckles[i].localRotation =
                    (built != null && i < built.Length ? built[i] : Quaternion.identity) * bend;
    }

    /// Nothing being cast: back on the weapon, solid, fingers round the grip.
    ///
    /// Resting there rather than out of sight is Chris's reference -- "it
    /// starts from both hands on the pistol" -- and it earns its keep twice
    /// over. The gesture becomes a hand *leaving* the weapon instead of a
    /// hand appearing from nowhere at the grip, and the view stops being a
    /// grey cube floating on its own.
    private void Idle()
    {
        Solid();

        if (hand == null)
            return;

        if (!restOnWeapon)
        {
            if (hand.gameObject.activeSelf)
                hand.gameObject.SetActive(false);

            return;
        }

        hand.gameObject.SetActive(true);
        Place(0f);
    }

    /// Gone, because this is not a hand this machine owns.
    private void Hide()
    {
        Solid();

        if (hand != null && hand.gameObject.activeSelf)
            hand.gameObject.SetActive(false);
    }

    /// Clears a dissolve left part-way through.
    ///
    /// While the renderers can still be written to, and before anything is
    /// deactivated: a hand put away mid-fade comes back half-dissolved
    /// otherwise, and the next cast opens on a hand with a hole in it.
    private void Solid()
    {
        if (writer != null && writer.Dirty && hand != null)
            writer.Write(hand.position, 0f);
    }
}
