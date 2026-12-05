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
    Ability = 3,
}

/*
 * One tick of a player's input, as the host simulates it.
 *
 * Look is a delta in degrees (x = pitch, y = yaw) gathered since the last
 * tick, not an absolute angle, so a dropped input costs a little aim rather
 * than snapping the view.
 */
public struct NetInput : INetworkInput
{
    public Vector2 Move;
    public Vector2 LookDelta;
    public NetworkButtons Buttons;
}
#endif
