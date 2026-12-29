#if UNITYPB_FUSION
using Fusion;
using UnityEngine;

/*
 * Puts a body back after it is out, and catches anyone who has left the
 * world.
 *
 * Chris, after playing: "when a player is out they are unable to move or
 * shot but nothing happens in the game and the player has to leave to
 * rejoin". That is exactly what protocol 7 built -- a body that is out stops
 * acting -- and nothing had ever been written to start it again, because
 * `NetworkArena` has no match layer at all.
 *
 * **This is not rounds.** No teams, no roster, no score, no win condition,
 * and this adds none of them. It is the smallest thing that makes the scene
 * playable for more than one life: wait a few seconds, put the body back on a
 * spawn point with its health restored, let go of it. When rounds arrive they
 * take this decision over and the answer becomes "at the start of the next
 * round" instead of "in three seconds". `Revive` is the seam that survives
 * that; the timer above it is the part meant to be thrown away.
 *
 * **Host only.** Every line that changes anything is behind HasStateAuthority:
 * the host decides when a body comes back and where, exactly as it decides
 * damage. A client is told through `RespawnTick` and draws a countdown off it.
 *
 * The out-of-bounds half is what `OutOfBounds` does in TestArena, with the
 * same reasoning -- a height rather than a volume, because nothing outside
 * the arena has ground under it, so one line well below the lowest floor
 * catches going over a wall, through one, or off anything. It lives on the
 * body here rather than in the scene because this scene has no `Combatant`
 * roster to walk.
 *
 * Health is not published from here. `NetHealth.FixedUpdateNetwork` already
 * publishes every tick on the host, so whatever this does to `Health` is on
 * the wire within a tick whichever order the two components happen to run in.
 * One tick is 1/60 s and nothing reads the gap.
 */
[RequireComponent(typeof(NetHealth))]
public class NetRespawn : NetworkBehaviour
{
    [Tooltip("Seconds between going out and coming back. A placeholder: rounds will take this over.")]
    [SerializeField]
    private float respawnDelay = 3f;

    [Tooltip("A body below this height has left the world. Well under the lowest floor in the scene.")]
    [SerializeField]
    private float floorY = -10f;

    /// The tick this body comes back on, or 0 while it is up.
    ///
    /// A tick rather than a duration, so it needs no stepping: every machine
    /// already agrees what tick it is, so this is written once when the body
    /// goes out and only read afterwards. Sent as "2.4 seconds left" it would
    /// have to be resent every tick and would still be wrong by the latency.
    [Networked] private int RespawnTick { get; set; }

    private Health health;
    private NetPlayer player;
    private NetLauncher launcher;

    /// Seconds until this body comes back, or 0 if it is not waiting. For the
    /// HUD, and safe to read on any machine.
    public float SecondsUntilRespawn
    {
        get
        {
            if (RespawnTick <= 0 || Runner == null)
                return 0f;

            float left = (RespawnTick - Runner.Tick) * Runner.DeltaTime;
            return left > 0f ? left : 0f;
        }
    }

    public bool WaitingToRespawn => RespawnTick > 0;

    private void Awake()
    {
        health = GetComponent<Health>();
        player = GetComponent<NetPlayer>();
    }

    public override void FixedUpdateNetwork()
    {
        // The host alone. A client re-running this tick must not decide that
        // a body comes back, and has nothing to decide it with anyway: the
        // tick it happens on is already on the wire.
        if (!HasStateAuthority || health == null)
            return;

        CatchFalling();
        Step();
    }

    /// Out of the world counts as being out, rather than as a free trip back
    /// to a spawn point -- the same call `OutOfBounds` makes in TestArena,
    /// for the same reason: a fight you can escape by dropping off the map is
    /// not a fight. The ordinary respawn below then brings you back.
    private void CatchFalling()
    {
        if (health.IsEliminated || transform.position.y > floorY)
            return;

        health.Eliminate(gameObject);
    }

    private void Step()
    {
        if (!health.IsEliminated)
        {
            // Up and about. Clear any stale deadline, which is how a HUD
            // knows to stop drawing a countdown.
            if (RespawnTick != 0)
                RespawnTick = 0;

            return;
        }

        if (RespawnTick <= 0)
        {
            RespawnTick = Runner.Tick + Mathf.Max(1, Mathf.RoundToInt(respawnDelay / Runner.DeltaTime));
            return;
        }

        if (Runner.Tick >= RespawnTick)
            Revive();
    }

    /// Back on your feet, somewhere else, whole.
    ///
    /// The order matters: moved first and brought back second, so there is no
    /// tick on which a living body is standing where it died -- which is a
    /// tick in which whoever was already aiming there shoots it again.
    private void Revive()
    {
        RespawnTick = 0;
        PlaceOnSpawnPoint();
        health.ResetHealth();
    }

    /// The launcher is found rather than referenced: this component lives on
    /// a prefab Fusion spawns at runtime, and a prefab cannot hold a
    /// reference to a scene object. Same answer `NetMarker` gives for the
    /// paintball pool. Cached after the first look, because a respawn is
    /// rare but a scene-wide search is not free.
    ///
    /// `UnityEngine.Object` spelled out: inside a NetworkBehaviour a bare
    /// `Object` is Fusion's own NetworkObject property, so the unqualified
    /// call does not compile.
    private void PlaceOnSpawnPoint()
    {
        if (player == null)
            return;

        if (launcher == null)
            launcher = UnityEngine.Object.FindAnyObjectByType<NetLauncher>();

        Transform point = launcher != null ? launcher.NextSpawnPoint() : null;

        // Somewhere beats nowhere: with no spawn points at all, put the body
        // above the origin rather than leaving it below the floor, where it
        // would fall out again and loop.
        Vector3 position = point != null ? point.position : Vector3.up;
        Quaternion rotation = point != null ? point.rotation : Quaternion.identity;

        // Teleport rather than the ability's MoveTo: this one *should* reset
        // the aim, because it is a spawn. That is exactly the distinction
        // NetAbilityBody.MoveTo draws from the other side.
        player.Teleport(position, rotation);
    }
}
#endif
