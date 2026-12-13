using UnityEngine;

/*
 * Everything an ability is allowed to know about the body casting it, gathered
 * once by the loadout and handed over by reference each tick.
 *
 * It exists because AbilityData is a ScriptableObject: one asset shared by
 * every body that has the ability assigned, including both teams and every
 * bot. An ability must therefore keep no state of its own — it reads this,
 * acts on it, and is done. Anything that has to persist belongs to the
 * loadout, which has one per body.
 *
 * Body is an IAbilityBody rather than the handful of components it used to
 * be. It carried a Transform, a CharacterController, a PlayerMovement and a
 * PlayerStance, and the networked body has not one of the four: PR 2 replaced
 * PlayerMovement with Simple KCC rather than porting it. See IAbilityBody.
 *
 * MoveInput rather than a velocity on purpose. "The direction you are moving"
 * is the tick's input, which is the same number on the host and on every
 * client; a measured velocity is a frame-rate-dependent after-effect of it and
 * would put two machines in different places.
 */
public struct AbilityContext
{
    public IAbilityBody Body;
    public Essence Essence;

    /// This tick's movement input, as the player pressed it: x is strafe, y is
    /// forward, both already clamped to the unit circle.
    public Vector2 MoveInput;

    public float DeltaTime;

    /// The direction the body is travelling, flat and normalised, falling back
    /// to the way it is facing when it is standing still. Standing still and
    /// casting something directional should send it forward rather than
    /// nowhere.
    public Vector3 MoveDirection
    {
        get
        {
            if (Body == null)
                return Vector3.forward;

            Quaternion facing = Body.Rotation;
            Vector3 world = facing * new Vector3(MoveInput.x, 0f, MoveInput.y);
            world.y = 0f;

            if (world.sqrMagnitude < 0.0001f)
            {
                world = facing * Vector3.forward;
                world.y = 0f;
            }

            return world.sqrMagnitude < 0.0001f ? Vector3.forward : world.normalized;
        }
    }
}
