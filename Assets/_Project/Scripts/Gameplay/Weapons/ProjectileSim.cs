using UnityEngine;

/*
 * Where a shot is, and what it hits, as functions of the tick.
 *
 * The pure core the shooting is built on. Nothing here reads Unity time,
 * allocates, rolls anything or keeps anything between calls: a tick number
 * goes in and a position comes out. So the caller decides what a tick is -- a
 * fixed step in TestArena, a real Fusion tick in NetworkArena -- and both get
 * the same flight from the same numbers.
 *
 * That is the shape AbilityLoadout already uses and the reason is the same: a
 * pure core with a thin adapter on each side ports without being rewritten.
 *
 * Nothing is integrated. PositionAt is a closed form, so a shot cannot drift,
 * a re-run of a past tick gets the identical answer rather than a fresh
 * approximation, and -- the reason it matters most -- the only state a shot
 * needs is its trajectory, which never changes. See Shot for what that buys.
 *
 * On the cast: whoever simulates casts, including a client predicting its own
 * fire, because the cast is what stops the ball at the wall. What a client
 * must not do is act on the hit; the damage is the state authority's to
 * decide, the same split NetHealth already uses. So these functions report
 * what happened and say nothing about who may believe it.
 */
public static class ProjectileSim
{
    /// Where the shot is at `tick`. Closed form: origin, plus velocity times
    /// elapsed, plus the usual half-g-t-squared.
    ///
    /// This is very slightly not what step-by-step integration gave before --
    /// Euler adds a whole step of gravity each time and so falls faster, by
    /// about 10 cm over a second of flight. The closed form is the more
    /// correct of the two, and it is the one that can be evaluated for any
    /// tick without having walked there.
    public static Vector3 PositionAt(in Shot shot, int tick, float deltaTime, float gravity)
    {
        float t = (tick - shot.FireTick) * deltaTime;
        if (t <= 0f)
            return shot.Origin;

        return shot.Origin
            + shot.Velocity * t
            + new Vector3(0f, 0.5f * gravity * t * t, 0f);
    }

    /// Has the shot outlived the weapon's lifetime by `tick`?
    public static bool Expired(in Shot shot, int tick, float deltaTime, float lifetime)
        => (tick - shot.FireTick) * deltaTime >= lifetime;

    /// Cast the ground the shot covers between the previous tick and this
    /// one. True if it struck something that is not the shooter.
    ///
    /// The cast is of the step rather than of the position, because a ball at
    /// 60 m/s covers 1.2 m in a 50 Hz tick: testing only where it has arrived
    /// could put it the far side of a thin wall without it ever having been
    /// inside one.
    ///
    /// `shooter` is the body that fired, and a hit on it is discarded rather
    /// than acted on. This is not hypothetical tidiness: the muzzle hangs off
    /// the camera pivot, so looking down puts it inside your own body, and
    /// the shot would otherwise land on your own legs. SphereCast hides half
    /// of that by design -- it does not report a collider the sphere already
    /// overlaps at the start, which covers the torso the muzzle is inside and
    /// not the legs below it, so the bug only appears when you aim at your
    /// feet.
    ///
    /// Discarding rather than casting again means a shot cannot hit something
    /// standing inside your own body in the same tick. That is a better trade
    /// than a second cast per tick per shot: the shot carries on, and the next
    /// tick starts clear of you.
    public static bool StepHits(in Shot shot, int tick, float deltaTime, in ShotRules rules, Transform shooter, out RaycastHit hit)
    {
        hit = default;

        Vector3 from = PositionAt(shot, tick - 1, deltaTime, rules.Gravity);
        Vector3 to = PositionAt(shot, tick, deltaTime, rules.Gravity);

        Vector3 step = to - from;
        float distance = step.magnitude;

        // The zero guard is not pedantry: the direction is step/distance, and
        // a shot that has not moved would hand the cast a NaN.
        if (distance <= 0f)
            return false;

        if (!Physics.SphereCast(
                from,
                rules.Radius,
                step / distance,
                out hit,
                distance,
                rules.HitLayers,
                QueryTriggerInteraction.Ignore))
            return false;

        if (shooter != null && hit.collider.transform.IsChildOf(shooter))
        {
            hit = default;
            return false;
        }

        return true;
    }

    /// A shot leaving the muzzle. The spread comes from the tick, so the same
    /// tick re-run produces the same shot rather than a fresh one -- which is
    /// the point of WeaponSpread being a function and not a roll.
    public static Shot Spawn(Vector3 origin, Quaternion muzzleRotation, WeaponData weapon, int tick)
    {
        Quaternion spread = WeaponSpread.Rotation(weapon.SpreadDegrees, tick);
        Vector3 direction = muzzleRotation * spread * Vector3.forward;

        return new Shot
        {
            Origin = origin,
            Velocity = direction * weapon.MuzzleVelocity,
            FireTick = tick,
        };
    }

    /// May the trigger fire at `simulationTime`, and if so when it may fire
    /// next. `nextFireTime` is an absolute time, not a countdown.
    ///
    /// Absolute and written only when a shot goes, which is what keeps it off
    /// the wire 50 times a second -- a cooldown counted down per tick would be
    /// a float changing every tick, exactly the cost Shot exists to avoid.
    ///
    /// The interval is *added* rather than the time being reset to now plus
    /// an interval. That difference is a real bug fixed: resetting throws away
    /// however far past the deadline the tick landed, which made the fire rate
    /// depend on the step size -- 8 shots a second came out as 67 in ten
    /// seconds at a 20 Hz step. Adding carries the remainder and gives 80 at
    /// any step size.
    ///
    /// The debt still has to be bounded, or a marker idle for a minute owes a
    /// minute of shots and fires them in a burst after the trigger has been
    /// released. The bound is the second line: if adding the interval leaves
    /// the deadline at or before now, the next tick would fire again, so put
    /// it a full interval past now instead.
    ///
    /// **That line is a fix, and the bug it fixes was "a tap shoots twice".**
    /// The bound used to be a floor of `simulationTime - interval` under the
    /// Max, which after an idle gap resolved to exactly `simulationTime` --
    /// and the gate below is `<`, so the next tick was already past it. Every
    /// burst therefore opened with two shots one tick apart.
    ///
    /// It survived its own test because the test started the clock at zero,
    /// where `nextFireTime` of 0 is *above* `simulationTime - interval` and
    /// the floor never applied. In play the tick clock is tens of seconds in
    /// and the floor always applies. If a timing test cannot fail, start its
    /// clock somewhere other than the origin.
    public static bool TryFire(ref float nextFireTime, float simulationTime, float shotsPerSecond)
    {
        if (shotsPerSecond <= 0f || simulationTime < nextFireTime)
            return false;

        float interval = 1f / shotsPerSecond;

        nextFireTime += interval;
        if (nextFireTime <= simulationTime)
            nextFireTime = simulationTime + interval;

        return true;
    }

    /// What a hit is worth and where it landed, ready to hand to a hitbox.
    ///
    /// Falloff is applied here, where the distance is known, because that is
    /// the weapon's business. The hit zone's multiplier is not: Health applies
    /// that, being the only thing told which hitbox was struck.
    public static PaintballHit Describe(in Shot shot, in RaycastHit hit, WeaponData weapon, GameObject shooter)
    {
        float distance = Vector3.Distance(shot.Origin, hit.point);

        return new PaintballHit
        {
            Point = hit.point,
            Normal = hit.normal,
            Target = hit.collider.gameObject,
            Shooter = shooter,
            Distance = distance,
            Damage = weapon.DamageAt(distance),
        };
    }
}

/*
 * The numbers every shot from one weapon flies by. Separate from Shot because
 * they are the same for all of them: gravity in each slot would be a float
 * networked per shot that never changes and could not differ.
 */
public readonly struct ShotRules
{
    public readonly float Gravity;
    public readonly float Radius;
    public readonly int HitLayers;
    public readonly float Lifetime;

    public ShotRules(float gravity, float radius, int hitLayers, float lifetime)
    {
        Gravity = gravity;
        Radius = radius;
        HitLayers = hitLayers;
        Lifetime = lifetime;
    }
}
