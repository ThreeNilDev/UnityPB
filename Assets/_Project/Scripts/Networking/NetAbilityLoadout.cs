#if UNITYPB_FUSION
using Fusion;
using UnityEngine;

/*
 * Runs AbilityLoadout from the tick, and puts the little of it that has to
 * agree across the wire on the wire.
 *
 * AbilityLoadout stays a plain MonoBehaviour, because TestArena has no runner
 * in it and is where a mechanic gets proved first -- Chris's standing
 * decision. So this is the same split Health and NetHealth use: the rules live
 * in the gameplay component and only the *result* is networked.
 *
 * **Only the state authority simulates.** That is the one decision in this
 * file worth arguing with, so here is the argument. Fusion re-runs past ticks
 * on whoever predicts, and AbilityLoadout's state -- which slots are running,
 * how long each has left, what is in the pool -- lives in plain fields that
 * know nothing about rollback. A client predicting its own casts would
 * re-spend essence on every re-simulation and never put it back. The host
 * never re-simulates, so running it there and nowhere else is correct with no
 * rollback support at all.
 *
 * What that costs is a round trip before your own teleport moves you. The
 * position itself is the KCC's, which *is* predicted and reconciled, so the
 * body does arrive smoothly rather than snapping -- it just arrives late.
 * Predicting the cast locally is the obvious next step and it needs the
 * loadout's state to be [Networked] and rollback-aware, which is a bigger job
 * than this one and should be done on purpose rather than by accident.
 *
 * **Two values travel and no more.** The pool's Available, and a bitmask of
 * which slots are running. Everything else a client wants is a function of
 * those two plus what is in the slots, and the slots are on the prefab and so
 * identical on every machine: AbilityLoadout.WriteActiveMask recomputes what
 * is locked, what is invested and how fast the pool refills, rather than
 * being told. Per-slot countdowns are not sent at all, because nothing draws
 * them -- a tile says running or not, not how many seconds are left.
 *
 * Nothing here is cosmetic, so nothing needs Runner.IsForward. The host does
 * not re-simulate and a client does not simulate, so there is no second pass
 * to guard against.
 */
[RequireComponent(typeof(AbilityLoadout))]
public class NetAbilityLoadout : NetworkBehaviour
{
    /// What is in the pool, as the host has it. The one continuously changing
    /// number here, and it is unavoidable: essence regenerates, and a meter
    /// that only moved when something was cast would be a worse lie than a
    /// float a tick.
    [Networked] private float Available { get; set; }

    /// One bit per slot, set while that slot is running. Changes when
    /// something starts or stops and at no other time.
    [Networked] private int ActiveSlots { get; set; }

    /// How many casts this body has got through, and which slot the last one
    /// came out of. Both change only when something is actually cast.
    ///
    /// These break the "two values and no more" rule above, so here is the
    /// argument for them. A one-shot ability leaves no trace in ActiveSlots:
    /// Teleport is not sustained, so the mask never moves and a client is
    /// told nothing at all about it. What it sees is a body that was over
    /// there and is now over here, in one frame, with no cause -- which is
    /// exactly what a dropped packet looks like, and exactly what Chris
    /// reported: "it feels like its a bug rather than feature".
    ///
    /// So the cause goes on the wire, and the effect is drawn from it.
    /// Nothing in the simulation reads either value; they are a cue for
    /// presentation and they are the minimum that can carry one.
    [Networked] private int Casts { get; set; }
    [Networked] private int CastSlot { get; set; }

    private AbilityLoadout loadout;
    private Essence essence;

    private void Awake()
    {
        loadout = GetComponent<AbilityLoadout>();
        essence = GetComponent<Essence>();

        // TestArena's adapter must not also run. Its FixedUpdate would step
        // the same simulation off the engine's fixed clock, beside the tick,
        // which is a second simulation of networked state and would double
        // the essence regen into the bargain.
        //
        // Awake runs on a disabled component, so the loadout still resolves
        // its own references and sizes its slot state. Setting this before
        // OnEnable also means the loadout never subscribes to RoundStarted,
        // which is right: there are no rounds in NetworkArena.
        if (loadout != null)
            loadout.enabled = false;
    }

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            // Essence filled itself in Awake; publish that rather than
            // letting the networked default of 0 read as an empty pool.
            Publish();
            return;
        }

        Mirror();
    }

    /// Called by NetPlayer from inside its own FixedUpdateNetwork, rather
    /// than being a FixedUpdateNetwork of its own.
    ///
    /// That is not tidiness. A passive that scales movement speed has to be
    /// applied *before* the move it is meant to scale, and the order two
    /// NetworkBehaviours' callbacks run in is a property of component order
    /// rather than of anything stated in the code. NetPlayer owns the move,
    /// so NetPlayer owns the order.
    public void Simulate(ref NetInput input, NetworkButtons previous)
    {
        if (loadout == null)
            return;

        if (!HasStateAuthority)
        {
            // A client predicting its own body still has to apply the
            // passives, or it predicts a slower body than the host simulates
            // and the two disagree about where it is on every tick for as
            // long as the ability is carried. The host's active mask is all it
            // needs; running the rules here is what is not safe.
            loadout.ApplyScales(input.Move, Runner.DeltaTime);
            return;
        }

        int presses = 0;
        if (input.Buttons.WasPressed(previous, NetButton.Ability1)) presses |= 1 << 0;
        if (input.Buttons.WasPressed(previous, NetButton.Ability2)) presses |= 1 << 1;
        if (input.Buttons.WasPressed(previous, NetButton.Ability3)) presses |= 1 << 2;
        if (input.Buttons.WasPressed(previous, NetButton.Ability4)) presses |= 1 << 3;

        // The press edge, taken here rather than sent as one. A button sent
        // as an edge is set for exactly one tick, and a tick that arrives
        // late or not at all would eat the cast -- the same bargain
        // NetTouchHud's buttons strike.
        loadout.Simulate(presses, input.Move, Runner.DeltaTime);

        Publish();
    }

    /// Render rather than FixedUpdateNetwork, because a client runs no
    /// FixedUpdateNetwork for a body it has no input authority over -- which
    /// is every other player -- and those are exactly the bodies whose
    /// essence a HUD would otherwise never see move. Same reason NetHealth
    /// mirrors there.
    public override void Render()
    {
        if (!HasStateAuthority)
            Mirror();
    }

    private void Publish()
    {
        if (essence != null)
            Available = essence.Available;

        ActiveSlots = loadout.ActiveMask();
        Casts = loadout.Activations;
        CastSlot = loadout.LastActivatedSlot;
    }

    private void Mirror()
    {
        // The mask first: it decides what is reserved, and therefore what the
        // ceiling is that the pool figure is clamped to.
        loadout.WriteActiveMask(ActiveSlots);

        if (essence != null)
            essence.WriteAvailable(Available);

        // Last, and after the position has been interpolated for this frame,
        // which Render guarantees. AbilityEffects reads the counter in
        // LateUpdate and takes the body's position either side of the change
        // as the ends of the streak, so the arrival has to be in place before
        // the cause of it is announced.
        loadout.WriteCasts(Casts, CastSlot);
    }
}
#endif
