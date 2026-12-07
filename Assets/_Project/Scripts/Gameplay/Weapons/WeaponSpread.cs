using UnityEngine;

/*
 * Where a shot actually went, worked out from a number rather than rolled.
 *
 * UnityEngine.Random cannot be used by anything that will be simulated: two
 * machines stepping the same tick have to agree on where the shot went, and
 * a shared global generator does not give them that -- it depends on how
 * many times anything else happened to call it first. Fusion also re-runs
 * past ticks when the host's answer arrives, and a re-run that rolls fresh
 * numbers produces a different shot than the one being corrected.
 *
 * So the cone offset is a pure function of a seed. Same seed, same shot, on
 * every machine and on every re-run. Under Fusion the seed is the tick the
 * shot was fired on; in TestArena it is a counter. Neither cares what the
 * other does.
 *
 * This lives here rather than in Marker because the projectiles need it too,
 * and because it is the kind of thing worth testing on its own.
 */
public static class WeaponSpread
{
    /// A rotation inside the cone, uniform per axis, matching what
    /// Random.Range(-s, s) on pitch and yaw used to produce.
    public static Quaternion Rotation(float degrees, int seed)
    {
        if (degrees <= 0f)
            return Quaternion.identity;

        return Quaternion.Euler(
            Signed(seed) * degrees,
            // A second, unrelated draw from the same seed. Mixing in a
            // constant rather than using seed + 1 keeps consecutive shots
            // from sharing a pitch with the next shot's yaw.
            Signed(seed ^ unchecked((int)0x9E3779B9)) * degrees,
            0f);
    }

    /// -1 to 1.
    private static float Signed(int seed) => Unit(seed) * 2f - 1f;

    /// 0 to just under 1. Built from the top 24 bits, which are the
    /// best-mixed, and scaled by an exact power of two so the division is
    /// exact on every machine.
    ///
    /// The seed is offset before hashing because **zero is a fixed point of
    /// this hash**: Hash(0) is 0, so seed 0 returned exactly the bottom of
    /// the range -- not a low draw, the mathematical floor, for any spread
    /// angle. Since the seed is a counter in TestArena, that was the first
    /// shot of every life going to the exact corner of the cone. Found by
    /// running the hash over its first few inputs rather than by reading it.
    ///
    /// The offset is the golden-ratio constant for no better reason than
    /// that it is the usual one to reach for; what matters is only that it
    /// is not zero. Checked against 20000 random offsets afterwards: the
    /// first sixteen seeds under this one are entirely ordinary, 34th
    /// percentile by mean, so there is nothing special about it and nothing
    /// to preserve if it ever needs changing.
    private static float Unit(int seed) =>
        (Hash(unchecked((uint)seed + 0x9E3779B9u)) >> 8) * (1f / 16777216f);

    /// A 32-bit integer hash with no platform-dependent behaviour: unsigned
    /// multiplication and shifts are exact and wrap identically everywhere,
    /// which float maths would not. Known as lowbias32.
    private static uint Hash(uint x)
    {
        unchecked
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
        }
        return x;
    }
}
