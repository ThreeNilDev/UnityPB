/*
 * How fast a body moves, in one place.
 *
 * These five numbers have to be the same on both bodies, and until protocol 10
 * one of them was not: PlayerMovement and StanceSettings crouched at 0.6 of
 * 5 m/s while NetPlayer carried its own 0.5, so the same game crouched at 3 m/s
 * offline and 2.5 online. Nothing caught it, because nothing compared them --
 * the two numbers were a hundred lines apart in two files that never mention
 * each other, and both looked deliberate where they sat.
 *
 * So they live here now, for the same reason the touch control sizes live in
 * TouchLayout: "make the bodies agree" should be one edit rather than an audit.
 * Both components default their serialised fields from these, and both scene
 * builders write them explicitly -- which matters, because a prefab keeps its
 * own serialised copy of every field and changing a default in code does
 * nothing to a prefab that already exists. That is exactly how 0.5 survived.
 *
 * Consts rather than a ScriptableObject on purpose. A field initialiser can
 * read a const, so the default a component is born with and the value a
 * builder writes are the same literal, and there is no asset to be missing on
 * a fresh clone. The cost is that changing one is a recompile, which for five
 * numbers that are changed about once a month is not a cost.
 *
 * NOT here: jumpSpeed (7) and jumpImpulse (6). Those two also differ between
 * the bodies, but a CharacterController given a vertical velocity and a
 * SimpleKCC given a jump impulse do not mean the same thing by the number, so
 * whether they actually produce different heights is unverified. Measuring
 * that is its own job; pretending they are one number would be worse than
 * leaving them apart.
 */
public static class MoveTuning
{
    /// Top speed standing, m/s.
    public const float Speed = 5f;

    /// What crouching multiplies it by. Matches StanceSettings' crouched
    /// profile, and the crouch blend tree is built for the product: 3 m/s.
    public const float CrouchMultiplier = 0.6f;

    /// How fast the body picks up speed on the ground, m/s per second.
    /// 60 against a 5 m/s top speed is about a twelfth of a second to full
    /// pace: a body with mass, not a body that is slow.
    public const float GroundAcceleration = 60f;

    /// How fast it sheds speed on the ground with nothing pressed, m/s per
    /// second. A little less than it accelerates, so stopping takes marginally
    /// longer than starting.
    public const float GroundFriction = 50f;

    /// How fast it can change horizontal speed in the air, m/s per second.
    /// Far lower than on the ground, and that gap is the point: it is what
    /// makes a jump commit to its arc instead of being steered about like a
    /// hovering camera.
    public const float AirAcceleration = 12f;
}
