#if UNITYPB_FUSION
using Fusion;
using UnityEngine;

/// Buttons sent with every tick. The values are bit positions in NetworkButtons,
/// so append new ones; renumbering breaks clients on an older build.
public enum NetButton
{
    Fire = 0,
    Crouch = 1,
    Jump = 2,
    // Slot 1 keeps bit 3, which is where the single generic "Ability" button
    // sat before there were four of them. Renaming a bit is free; renumbering
    // one is not, so the other three were appended rather than the set being
    // tidied up from 0. Nothing consumed bit 3 before this, so the rename
    // cost nothing either.
    Ability1 = 3,
    Ability2 = 4,
    Ability3 = 5,
    Ability4 = 6,
    // Appended at 7, like the three ability bits above it and for the same
    // reason: renaming a bit is free and renumbering one breaks every peer
    // on an older build, silently, because a mismatched bit field errors on
    // neither machine.
    SwapWeapon = 7,
}

/*
 * One tick of a player's input, as the host simulates it.
 *
 * Look is sent twice over, as a delta and as an absolute, because the two
 * are wanted for different things and neither does both jobs.
 *
 * LookDelta is what moves the view: degrees gathered since the last tick, so
 * a dropped input costs a little aim rather than snapping the view. That is
 * PR 2's decision and it is right for movement.
 *
 * Aim is where the player was actually pointing, in absolute degrees, and it
 * exists because a delta cannot answer that question. AddLookRotation
 * accumulates, so the host's idea of a client's aim is the running sum of
 * every delta it received while the client's is the sum of every delta it
 * sent -- and any input lost, repeated or re-simulated drives those apart
 * *permanently*, since there is nothing absolute to resync to. For the view
 * that is the "little aim" the comment above accepts. For shooting it is not
 * survivable: the host decides damage, so the client's shot lands where the
 * host thinks it was aiming rather than where it was.
 *
 * That is not a theory. It showed up as a client having to plaster the host
 * in paint for one hit to count, while the client's own screen showed the
 * paint landing on the body -- the client's cast hitting and the host's,
 * from a drifted angle, missing.
 *
 * So anything that has to agree with what the player saw uses Aim. Movement
 * keeps using LookDelta.
 */
public struct NetInput : INetworkInput
{
    public Vector2 Move;
    public Vector2 LookDelta;
    public NetworkButtons Buttons;

    /// Absolute pitch (x) and yaw (y) in degrees, as the shooter's own camera
    /// had them when the tick was collected.
    public Vector2 Aim;
}
#endif
