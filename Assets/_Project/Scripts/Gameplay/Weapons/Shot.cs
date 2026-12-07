using UnityEngine;

/*
 * One shot in flight, as data.
 *
 * Nothing but numbers, deliberately. The decision is that paintballs live in
 * a [Networked] buffer on the shooter rather than being a NetworkObject each,
 * and this struct is what that buffer holds -- so it may contain only what
 * Fusion can put on a wire. Vector3 and float it can; a reference to a
 * weapon, a shooter or a visible ball it cannot, and none of those are here.
 * They belong to whatever owns the buffer, and a marker has exactly one
 * weapon and one owner, so there is nothing per-shot to keep.
 *
 * TimeLeft doubles as the liveness flag: above zero means this slot holds a
 * live shot. A separate bool would be a second record of the same fact, and
 * the two could disagree -- a slot marked alive with no time left, or the
 * reverse, is a shot that either never clears or never flies.
 */
public struct Shot
{
    public Vector3 Position;
    public Vector3 Velocity;

    /// Where it was fired from, kept so the distance it flew can be had in
    /// one subtraction at impact rather than accumulated every step. It is
    /// also the right number: range falloff is about how far the target was
    /// from the muzzle, not how long the arc was.
    public Vector3 Origin;

    /// Seconds of flight left. Above zero means this slot is in use.
    public float TimeLeft;

    public bool InFlight => TimeLeft > 0f;
}

/// What one step did to a shot. Returned rather than inferred, because
/// "expired" and "hit" both free the slot and only one of them is worth
/// telling anybody about.
public enum ShotOutcome
{
    /// Still flying. Position and velocity have moved on.
    Flying,

    /// Out of lifetime without hitting anything. The slot is free.
    Expired,

    /// Hit something. The slot is free and there is a hit to report.
    Hit,
}
