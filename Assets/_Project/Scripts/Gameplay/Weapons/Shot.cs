using UnityEngine;

/*
 * One shot in flight, as the trajectory it will follow -- not as where it
 * currently is.
 *
 * That distinction is the whole design and it is worth being plain about,
 * because the obvious version is the wrong one. A shot that stores its
 * position has to have that position written every tick, and this array
 * becomes a [Networked] buffer: 32 slots of changing position and velocity is
 * close to 900 bytes of altered state per tick per shooter, which is not a
 * thing to send 50 times a second with mobile on the list. (I built the
 * obvious version first. The bandwidth is what sent me back.)
 *
 * A trajectory does not change. Origin, velocity and the tick it was fired on
 * are written once when the trigger goes and once more when the slot is
 * freed, and never in between -- so delta compression has nothing to send for
 * a shot in mid-air. Where it *is* comes from ProjectileSim.PositionAt, which
 * is a closed form over those three numbers and the current tick.
 *
 * This is the same rule the round clock already follows and for the same
 * reason: derived, never accumulated. Nothing ticks it, so nothing drifts,
 * and a re-run of a past tick gets the identical answer rather than a
 * re-integrated approximation of it.
 *
 * Numbers only, because Fusion cannot put a reference on a wire. Nothing here
 * points at a weapon, a shooter or a visible ball; those belong to whatever
 * owns the buffer, and a marker has exactly one of each.
 */
public struct Shot
#if UNITYPB_FUSION
    // Fusion's weaver refuses a struct in a NetworkArray unless it carries
    // this: "Structs need to implement either INetworkStruct or
    // INetworkInput". It is a bare marker with no members, so it costs
    // nothing here -- and it is behind the define because TestArena has to
    // keep compiling with the SDK absent, which is what FusionDefineToggle
    // arranges.
    : Fusion.INetworkStruct
#endif
{
    /// The muzzle, at the tick the trigger went. Also what range falloff is
    /// measured from: how far the target was from the gun, not how long the
    /// arc turned out to be.
    public Vector3 Origin;

    /// Speed and direction at the muzzle, before gravity has had any say.
    public Vector3 Velocity;

    /// The tick the shot was fired on, and the slot's liveness flag: zero
    /// means nothing is here.
    ///
    /// Zero works as "empty" because no shot is ever fired on tick 0 -- that
    /// tick is before a session is running, and TestArena's stand-in counter
    /// starts at 1 for the same reason. A separate bool would be a second
    /// record of one fact, and two records can disagree.
    public int FireTick;

    public bool Occupied => FireTick > 0;
}
