#if UNITYPB_FUSION
using Fusion;
using UnityEngine;

/*
 * Makes one body's health agree across the wire, without Health knowing that
 * a wire exists.
 *
 * Health is a plain MonoBehaviour and stays one, because TestArena has no
 * runner in it and is where a mechanic gets proved first. So the rules live
 * there and only the *number* is networked:
 *
 *   host    runs the rules. Something calls Health.TakeHit or ApplyDamage,
 *           Health does the arithmetic it has always done, and this copies
 *           the result into [Networked] state.
 *   client  is told. The [Networked] value is copied back into Health, which
 *           re-runs nothing -- the host already decided, and running the
 *           rules again here would take the damage twice.
 *
 * Damage is therefore host-authoritative with no client prediction, which is
 * the right default: a client that predicted a kill and was overruled has
 * already played the death.
 *
 * Why the two directions sit in different callbacks. FixedUpdateNetwork does
 * not run on a client for a body it has no input authority over -- which is
 * every other player -- so a mirror written there would never run on the
 * bodies that need it most. Render runs every frame on everything.
 */
[RequireComponent(typeof(Health))]
public class NetHealth : NetworkBehaviour
{
    [Networked] private float Points { get; set; }
    [Networked] private bool Eliminated { get; set; }

    /// Whether this body is out of the round.
    ///
    /// The networked value and not `Health.IsEliminated`, because this is
    /// read inside `FixedUpdateNetwork`, where a client re-running an old
    /// tick has to get *that tick's* answer. Health is a plain MonoBehaviour
    /// whose field is mirrored in `Render`, so it only ever holds the latest
    /// value and is never rolled back; gating a tick on it would mean a
    /// client re-simulating the moment of death with hindsight. This one
    /// Fusion restores per tick, and a proxy has it too.
    public bool IsOut => Eliminated;

    private Health health;

    private void Awake() => health = GetComponent<Health>();

    public override void Spawned()
    {
        if (HasStateAuthority)
        {
            // Health set itself to full in Awake; publish that rather than
            // letting the networked value's default of 0 count as a corpse.
            Publish();
            return;
        }

        Mirror();
    }

    public override void FixedUpdateNetwork()
    {
        if (HasStateAuthority)
            Publish();
    }

    public override void Render()
    {
        if (!HasStateAuthority)
            Mirror();
    }

    /// Host: whatever Health now says is the truth.
    private void Publish()
    {
        health.ReadState(out float points, out bool eliminated);
        Points = points;
        Eliminated = eliminated;
    }

    /// Client: whatever the host says is the truth.
    private void Mirror() => health.WriteState(Points, Eliminated);
}
#endif
