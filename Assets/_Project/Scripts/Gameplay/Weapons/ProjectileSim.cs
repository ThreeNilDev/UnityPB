using UnityEngine;

/*
 * Flying a shot, as a function.
 *
 * This is the pure core the shooting is built on: it takes its delta as an
 * argument, reads no Unity time, allocates nothing and rolls nothing. The
 * caller decides what a step is -- a fixed frame in TestArena, a tick under
 * Fusion -- and both get the same flight out of it. That is the shape
 * AbilityLoadout already uses, and the reason for it is the same: a pure core
 * with a thin adapter on each side ports without being rewritten.
 *
 * Shots are passed by ref rather than returned so the caller's storage stays
 * the only state. A Shot[] is written in place; a Fusion NetworkArray<Shot>
 * is copy-modify-write, which is the same call with two lines around it.
 * Either way this file holds nothing between steps.
 *
 * On the cast: everyone who steps a shot casts, including a client with no
 * say over the outcome, because the cast is what stops the ball at the wall
 * and a shot that visibly carries on through one is wrong on any machine.
 * What a client must not do is act on the hit -- the damage is the state
 * authority's to decide, the same split NetHealth already uses. So Step
 * reports the hit and says nothing about who may believe it.
 */
public static class ProjectileSim
{
    public static ShotOutcome Step(ref Shot shot, in ShotRules rules, float deltaTime, out RaycastHit hit)
    {
        hit = default;

        shot.TimeLeft -= deltaTime;
        if (shot.TimeLeft <= 0f)
        {
            shot.TimeLeft = 0f;
            return ShotOutcome.Expired;
        }

        shot.Velocity.y += rules.Gravity * deltaTime;
        Vector3 step = shot.Velocity * deltaTime;
        float distance = step.magnitude;

        // Sphere-cast the step rather than simply adding it. A ball at 60 m/s
        // covers 1.2 metres in a 50 Hz step, so moving it in one go could put
        // it the far side of a thin wall without ever having been inside it.
        // The cast tests the whole path between where it is and where it is
        // going.
        //
        // The zero guard is not pedantry: a direction of step/distance is a
        // division, and a stationary shot would hand the cast a NaN.
        if (distance > 0f && Physics.SphereCast(
                shot.Position,
                rules.Radius,
                step / distance,
                out hit,
                distance,
                rules.HitLayers,
                QueryTriggerInteraction.Ignore))
        {
            // Stop it where it struck, not where the step would have ended.
            // Anything drawing the last frame of this shot wants the surface.
            shot.Position = hit.point;
            shot.TimeLeft = 0f;
            return ShotOutcome.Hit;
        }

        shot.Position += step;
        return ShotOutcome.Flying;
    }
}

/*
 * The numbers every shot from one weapon flies by. Separate from Shot
 * because they are the same for all of them: putting gravity in each shot
 * would network one float per slot that never changes and could not differ.
 */
public readonly struct ShotRules
{
    public readonly float Gravity;
    public readonly float Radius;
    public readonly int HitLayers;

    public ShotRules(float gravity, float radius, int hitLayers)
    {
        Gravity = gravity;
        Radius = radius;
        HitLayers = hitLayers;
    }
}
