#if UNITYPB_FUSION
using Fusion;
using Fusion.Addons.SimpleKCC;
using UnityEngine;

/*
 * A networked player body: predicted, host-authoritative movement and look.
 *
 * FixedUpdateNetwork runs on the host for every player and, on a client, for
 * its own player only, including re-runs of past ticks when the host's answer
 * arrives. So everything here reads from the tick's input and networked state
 * only: no Time.deltaTime, no Update, no UnityEngine.Random.
 *
 * Everyone else's body is interpolated between snapshots by the KCC.
 */
[RequireComponent(typeof(SimpleKCC))]
public class NetPlayer : NetworkBehaviour
{
    [SerializeField] private float moveSpeed = MoveTuning.Speed;

    [Tooltip("0.6, matching StanceSettings' crouched profile offline. It was 0.5 until protocol 10, which meant the same game crouched at two different speeds depending on the scene -- and the crouch blend tree, built for 3 m/s, would never have reached its full clip at 2.5.")]
    [SerializeField] private float crouchSpeedMultiplier = MoveTuning.CrouchMultiplier;

    [Tooltip("Upward speed at take-off, m/s. It is a Simple KCC impulse, divided by the Rigidbody's mass -- which is 1, so the number IS the speed and matches PlayerMovement's jumpSpeed. Spawned warns if the mass ever stops being 1.")]
    [SerializeField] private float jumpImpulse = MoveTuning.JumpSpeed;

    [Tooltip("Gravity while going up, m/s per second. Must match PlayerMovement's riseGravity.")]
    [SerializeField] private float riseGravity = MoveTuning.RiseGravity;

    [Tooltip("Gravity while going down, m/s per second. Must match PlayerMovement's fallGravity.")]
    [SerializeField] private float fallGravity = MoveTuning.FallGravity;

    [Tooltip("Gravity while going up with jump already released, m/s per second. Must match PlayerMovement's cutGravity.")]
    [SerializeField] private float cutGravity = MoveTuning.CutGravity;

    [Header("Acceleration")]
    [Tooltip("How fast the body picks up speed on the ground, m/s per second. Must match PlayerMovement's, or the two bodies accelerate differently.")]
    [SerializeField] private float groundAcceleration = MoveTuning.GroundAcceleration;

    [Tooltip("How fast the body sheds speed on the ground with nothing pressed, m/s per second.")]
    [SerializeField] private float groundFriction = MoveTuning.GroundFriction;

    [Tooltip("How fast the body can change its horizontal speed in the air, m/s per second. Low, so a jump commits to its arc.")]
    [SerializeField] private float airAcceleration = MoveTuning.AirAcceleration;

    [Tooltip("Pitches with the view. Holds the first-person camera.")]
    [SerializeField] private Transform cameraPivot;

    [SerializeField] private Camera viewCamera;

    [Tooltip("Hidden for the local player so it doesn't block its own view.")]
    [SerializeField] private GameObject body;

    private SimpleKCC kcc;
    private NetAbilityLoadout abilities;
    private NetHealth health;

    /// What this body is carrying. A mirror of HeldWeapon, not an authority:
    /// nothing but the block in FixedUpdateNetwork below may write to it.
    private WeaponSlots slots;

    /// Abilities get their own multiplier channel, kept apart from the crouch
    /// multiplier so that both can apply at once rather than the last writer
    /// winning. Plain fields rather than [Networked] on purpose: they are
    /// rebuilt from scratch every tick by whatever is assigned, so they are
    /// derived state and a re-run of the same tick produces the same pair.
    /// That is the same rule the round clock and the shot trajectories follow.
    private float abilitySpeedScale = 1f;
    private float abilityJumpScale = 1f;

    /// An upward kick an ability asked for this tick, waiting for the move
    /// that will spend it. A plain field and not [Networked] on purpose: the
    /// loadout is simulated above kcc.Move in this very method, so this is
    /// written and consumed inside one tick and never survives to the next.
    /// A re-run of the same tick writes the same value from the same input,
    /// which is the test derived state has to pass.
    private float pendingJump;

    /// Whether the crouch button was held on the tick being simulated. Read
    /// by NetAbilityBody: this body has no stances, so the button is as close
    /// as an ability can get to asking whether it is crouched.
    private bool crouching;

    public bool IsCrouching => crouching;

    public void ResetAbilityScales()
    {
        abilitySpeedScale = 1f;
        abilityJumpScale = 1f;
    }

    public void ScaleAbilitySpeed(float scale) => abilitySpeedScale *= scale;

    public void ScaleAbilityJump(float scale) => abilityJumpScale *= scale;

    [Networked] private NetworkButtons PreviousButtons { get; set; }

    /// Horizontal velocity, world space, y always zero.
    ///
    /// Networked, and that is not optional. Acceleration makes the move depend
    /// on how fast the body was already going, so this is simulation state
    /// that a re-run of a tick has to start from: kept as a plain field, a
    /// client correcting an old tick would accelerate from today's speed
    /// toward a past target and arrive somewhere the host never put it, every
    /// time a packet was late. That is a rubber-band that never heals.
    ///
    /// It was tempting to derive this from the KCC's RealVelocity instead and
    /// pay no bytes, since that comes off networked position and so rolls back
    /// for free. NetMarker's header is the argument against: the aim used to
    /// be taken from the KCC's own accumulated look rotation for exactly that
    /// kind of reason, and the drift it caused never healed either. Twelve
    /// bytes a tick is cheaper than that lesson twice.
    [Networked] private Vector3 PlanarVelocity { get; set; }

    /// Which weapon slot is in this body's hands. Protocol 11.
    ///
    /// [Networked] and not derived, for the reason the aim is absolute and
    /// not a sum of deltas: this is the running total of every swap ever
    /// pressed, and an accumulated value is not a shared value. One dropped
    /// or repeated press and the host would think you were holding a gun
    /// while you thought you had a sword, permanently and with nothing on
    /// either machine to say so -- and the host is the one that decides
    /// whether your trigger does anything, so it would be the host that was
    /// right and you that could not shoot.
    ///
    /// It is also simulation rather than presentation, which is what puts it
    /// on the wire at all: a katana does not fire, so which weapon is out
    /// changes what a tick does.
    [Networked] private int HeldWeapon { get; set; }

    /// Whether the rise in progress may be cut short by letting go of jump.
    ///
    /// [Networked] and not a plain field, because unlike pendingJump this one
    /// has to live for the whole rise -- fifteen ticks or so -- rather than
    /// being spent inside the tick that set it. It cannot be derived from the
    /// input either: "did THIS rise start with the jump button" is a fact
    /// about a past tick, and a client re-simulating would have no way to work
    /// it out from the present one.
    ///
    /// What it is for is keeping the teleport out of the cut. A blink hands
    /// the body an upward velocity and nobody is holding jump when it lands,
    /// so without this every upward blink would be cut to a fraction of its
    /// height by a button the player had no reason to be touching.
    [Networked] private bool JumpCuttable { get; set; }

    public static NetPlayer Local { get; private set; }

    private void Awake()
    {
        kcc = GetComponent<SimpleKCC>();
        abilities = GetComponent<NetAbilityLoadout>();
        health = GetComponent<NetHealth>();
        slots = GetComponent<WeaponSlots>();
    }

    public override void Spawned()
    {
        // Seeded with the fall rate; FixedUpdateNetwork then picks one every
        // tick. Falling is the right thing to be doing before the first tick,
        // since a body is spawned above its mark and settles onto it.
        kcc.SetGravity(fallGravity);

        // The jump impulse is divided by the Rigidbody's mass inside Simple
        // KCC -- EnvironmentProcessor.SetDynamicVelocity, read out of the DLL
        // with ikdasm. At mass 1 the impulse is the take-off speed in m/s and
        // agrees with PlayerMovement; at any other mass the networked body
        // silently jumps a different height from the offline one and nothing
        // in the inspector says so. One line beats remembering it.
        if (TryGetComponent(out Rigidbody rb) && !Mathf.Approximately(rb.mass, 1f))
        {
            Debug.LogWarning(
                "NetPlayer: the Rigidbody mass is " + rb.mass + ", not 1. Simple KCC "
                + "divides the jump impulse by it, so this body takes off at "
                + (jumpImpulse / rb.mass) + " m/s instead of " + jumpImpulse
                + " and jumps a different height from the offline body.", this);
        }

        bool mine = HasInputAuthority;
        if (viewCamera != null)
        {
            viewCamera.enabled = mine;
            if (viewCamera.TryGetComponent(out AudioListener listener))
                listener.enabled = mine;
        }

        // Your own body is drawn as a shadow and nothing else, rather than
        // switched off. It used to be switched off, which was fine while the
        // camera was always at the eyes and wrong the moment it was not:
        // ViewPerspective pulls the camera out behind the shoulder for a blink
        // or a jump, and an inactive body means third person looks at an empty
        // patch of floor.
        //
        // Shadows-only is also what TestArena has always done with the local
        // body -- see CharacterBuilder.MakeMannequin's firstPerson flag -- so
        // the two bodies now rest in the same state and one component can
        // reveal either. It costs a shadow being cast and buys the oldest
        // cheap cue in a first-person game: being able to see where you are
        // standing.
        //
        // Whether the body is active at all stays this component's business.
        // ViewPerspective only ever changes how it is drawn.
        if (body != null)
        {
            if (mine)
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            else
                body.SetActive(true);
        }

        // Your own zone view goes too, and separately: the hitboxes are not
        // children of the visual, so nothing done to the body reaches them --
        // and your own torso box is 0.4 m in front of your own eyes, which
        // fills the screen with translucent orange. Other people's are the
        // ones worth seeing.
        //
        // Left off even in third person. The camera is behind your shoulder
        // for about a second at a time, and zones blinking on and off with it
        // would read as a glitch rather than as information.
        if (mine && TryGetComponent(out HitboxView zones))
            zones.enabled = false;

        if (mine)
            Local = this;

        name = $"Player {Object.InputAuthority.PlayerId}{(mine ? " (you)" : "")}";
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Local == this)
            Local = null;
    }

    public override void FixedUpdateNetwork()
    {
        if (!GetInput(out NetInput input))
            return;

        kcc.AddLookRotation(input.LookDelta);

        // A body that is out takes no further part: no move, no jump, no
        // casting. Done by blanking the tick's input rather than by returning
        // early, so that three things still happen — gravity still settles
        // the body where it fell, the loadout still counts its timers down,
        // and the speed and jump scales are still reset to neutral. A surge
        // that was running at the moment of death has to end, not freeze at
        // full strength.
        //
        // Look is deliberately left above this, so it keeps working. It
        // changes nothing in the match, and being frozen facing a wall is a
        // worse way to be dead than being able to watch what happens next.
        if (health != null && health.IsOut)
        {
            input.Move = Vector2.zero;
            input.Buttons = default;
        }

        // Read off the tick's input rather than kept as state, so a re-run of
        // the same tick gets the same answer.
        crouching = input.Buttons.IsSet(NetButton.Crouch);

        // Abilities run before the move, and that order is why this is a call
        // from here rather than a FixedUpdateNetwork of its own. A passive
        // that scales speed has to scale the speed *this* tick uses; applied
        // after the move it would land a tick late, and on the tick a surge
        // ended it would not land at all. The order two NetworkBehaviours'
        // callbacks run in is a property of component order rather than of
        // anything written down, so the one that owns the move owns the
        // order. Simulate resets the scales to neutral itself.
        if (abilities != null)
            abilities.Simulate(ref input, PreviousButtons);

        float speed = moveSpeed * abilitySpeedScale;
        if (crouching)
            speed *= crouchSpeedMultiplier;

        // Where the body is trying to get to...
        Vector3 wish = kcc.TransformRotation * new Vector3(input.Move.x, 0f, input.Move.y) * speed;

        // ...and the part that gives it mass: it travels toward that rather
        // than arriving at it. The same arithmetic as PlayerMovement, with the
        // same three rates, so the two bodies accelerate identically.
        //
        // MoveTowards rather than a lerp, because a fixed rate times delta is
        // exact: the same tick re-run with the same starting velocity gives the
        // same answer, which an exponential approach toward a target does not
        // promise once a tick is simulated twice.
        bool grounded = kcc.IsGrounded;
        float rate = grounded
            ? (wish.sqrMagnitude > 0.0001f ? groundAcceleration : groundFriction)
            : airAcceleration;

        Vector3 velocity = Vector3.MoveTowards(PlanarVelocity, wish, rate * Runner.DeltaTime);
        velocity.y = 0f;
        PlanarVelocity = velocity;

        float jump = 0f;
        // The swap, before anything reads the held weapon this tick. An edge
        // against the previous tick's buttons, like jump: the collector sends
        // a LEVEL, so the edge has to be taken here or a tick whose input was
        // lost or repeated would swallow the press or double it.
        //
        // Only the authority advances it. A client re-running a past tick
        // would otherwise swap again on every re-simulation, which is the
        // same reason the ability loadout is simulated on the host alone.
        if (Object.HasStateAuthority
            && slots != null
            && input.Buttons.WasPressed(PreviousButtons, NetButton.SwapWeapon))
        {
            slots.Swap();
            HeldWeapon = slots.Index;
        }

        // Everyone, every tick, authority included: the mirror is what makes
        // a client's marker, camera and HUD agree with the host's about what
        // is in its hands. Select is silent when nothing changes, so this is
        // an int comparison on the fifty ticks a second where it has not.
        if (slots != null)
            slots.Select(HeldWeapon);

        if (input.Buttons.WasPressed(PreviousButtons, NetButton.Jump) && grounded)
        {
            jump = jumpImpulse * abilityJumpScale;
            JumpCuttable = true;
        }

        // An ability's kick wins over the jump button rather than adding to
        // it. Both are "how fast upward does this tick start", and summing
        // them would make a blink pressed on the same tick as a jump throw you
        // roughly twice as high as either -- a two-button trick nobody
        // designed, reachable by accident, and impossible to aim.
        if (pendingJump > 0f)
        {
            jump = pendingJump;
            pendingJump = 0f;
        }

        // Up at one of two rates, down at a third, chosen fresh every tick.
        // Everything it reads is either this tick's input or state that rolls
        // back with the KCC, so a re-simulated tick picks the same one.
        //
        // `jump > 0f` has to be in the rising test. RealVelocity is measured
        // from the LAST move, so on the tick a jump is applied it still reads
        // zero or negative, and the take-off tick would get the fall rate --
        // one tick of the wrong gravity on the one tick that decides the
        // height. It is also why the cut cannot bite on the take-off tick,
        // which is correct: you cannot have let go of a button you are in the
        // act of pressing.
        bool rising = jump > 0f || kcc.RealVelocity.y > 0f;
        bool cutting = JumpCuttable && !input.Buttons.IsSet(NetButton.Jump);
        kcc.SetGravity(rising
            ? (cutting ? cutGravity : riseGravity)
            : fallGravity);

        kcc.Move(velocity, jump);

        PreviousButtons = input.Buttons;
    }

    /// Pitch (x) and yaw (y) in degrees, as this body is currently aiming.
    ///
    /// Public so NetInputCollector can report the local player's aim back as
    /// an absolute with every tick. See NetInput.Aim for why a delta alone
    /// is not enough.
    public Vector2 LookRotation => kcc != null ? kcc.GetLookRotation(true, true) : Vector2.zero;

    /// Host only. Moves the body without the KCC sliding it there.
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        kcc.SetPosition(position);
        kcc.SetLookRotation(0f, rotation.eulerAngles.y);
        ResetPlanarVelocity();
    }

    /// Forget the horizontal momentum. For a body that arrived somewhere
    /// without having travelled there: a spawn, a respawn, a teleport.
    ///
    /// Since protocol 10 the move depends on how fast the body already was, so
    /// this is no longer a no-op the way it would have been: without it, being
    /// respawned after falling out of the world puts you on the spawn point
    /// still carrying the speed you ran off the edge with. It is the networked
    /// half of PlayerMovement.CancelFall.
    public void ResetPlanarVelocity() => PlanarVelocity = Vector3.zero;

    /// Leave the body travelling at this world velocity. The networked half
    /// of PlayerMovement.Launch, and it has to split the vector in two,
    /// because this body keeps its horizontal speed and its vertical speed in
    /// different places: the horizontal is ours and [Networked], the vertical
    /// is the KCC's and is only reachable through the impulse argument of
    /// kcc.Move. Hence pendingJump rather than a second velocity.
    ///
    /// Called from NetAbilityBody.MoveTo, which has already reset both, so
    /// this sets rather than adds -- see PlayerMovement.Launch for why a
    /// blink's lift must not depend on how long you had been falling.
    public void Launch(Vector3 velocity)
    {
        PlanarVelocity = new Vector3(velocity.x, 0f, velocity.z);

        // An ability threw the body; that rise is not a jump and must not be
        // cut by jump being unpressed. Cleared here rather than where the
        // impulse is spent, so that it happens for EVERY launch and not only
        // an upward one -- PlayerMovement.Launch clears it unconditionally and
        // the two bodies have to agree about this as about everything else.
        JumpCuttable = false;

        // Max as belt and braces, not as the decision: TeleportAbility
        // already refuses to hand out a downward exit, precisely so that
        // the two bodies agree -- see ExitVelocity there. A negative
        // impulse has no meaning to kcc.Move, so one arriving here would
        // be a dive on the offline body and nothing at all on this one.
        pendingJump = Mathf.Max(0f, velocity.y);
    }

    /// Mirror the held weapon on every machine, every frame.
    ///
    /// **A proxy never runs FixedUpdateNetwork**, so the mirror in the tick
    /// reaches the host and the input authority and nobody else -- which
    /// would mean everyone in the session watching a stranger swap to a
    /// katana and still holding a gun. Same split NetHealth already lives
    /// with, and the same answer: the simulation reads the value in the
    /// tick, and the view is brought into line in Render.
    ///
    /// Both are kept, not one. The tick's copy is what NetMarker's trigger
    /// gate reads, and that has to be this tick's answer on a client
    /// re-running a past one; Render is a frame behind and would be the
    /// wrong number to simulate from. Select is silent when nothing changes,
    /// so the duplicate costs an int comparison.
    public override void Render()
    {
        if (slots != null)
            slots.Select(HeldWeapon);
    }

    // Runs after Render, once the body has been interpolated for this frame.
    private void LateUpdate()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority || cameraPivot == null)
            return;

        Vector2 pitchOnly = kcc.GetLookRotation(true, false);
        cameraPivot.localRotation = Quaternion.Euler(pitchOnly.x, 0f, 0f);
    }
}
#endif
