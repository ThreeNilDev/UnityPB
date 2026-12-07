using UnityEngine;

/*
 * The visible ball. A view now, and nothing else.
 *
 * It used to fly itself: gravity, the sphere-cast, the falloff and the damage
 * were all in its Update, one GameObject per shot. That is gone, because two
 * machines have to agree where a shot is and an object integrating its own
 * Time.deltaTime cannot give them that -- and because a NetworkObject per
 * paintball is a known scaling trap with an automatic marker and mobile on
 * the list. The flight is data in a buffer on the marker, stepped by
 * ProjectileSim; this is what the player sees of it.
 *
 * Nothing here is simulation, so nothing here has to be deterministic or
 * frame-rate independent. A view that arrives a frame late, or never, costs
 * the player a glimpse of a ball and costs the game nothing -- which is the
 * whole reason for splitting it this way round.
 */
public class Paintball : MonoBehaviour
{
    /// Put the ball where the data says the shot is.
    public void MoveTo(Vector3 position) => transform.position = position;
}
