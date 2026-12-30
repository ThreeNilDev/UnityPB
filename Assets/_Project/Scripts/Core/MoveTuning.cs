/*
 * How fast a body moves, in one place.
 *
 * These eight numbers have to be the same on both bodies, and until protocol 10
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
 * a fresh clone. The cost is that changing one is a recompile, which for a
 * handful of numbers changed about once a month is not a cost.
 *
 * Jump used to be excluded from this file, with a note saying a
 * CharacterController given a vertical velocity and a SimpleKCC given a jump
 * impulse might not mean the same thing by the number, so folding them
 * together would be guessing. That was the right call to make and the wrong
 * thing to leave standing: it was measured on 2026-12-30 and they DO mean the
 * same thing, so the two numbers were simply different jumps.
 *
 * How it was measured, since the addon ships as a DLL and known risk 7 says
 * not to write against an API from memory: Fusion.Addons.SimpleKCC.dll was
 * disassembled with the ikdasm that ships inside Unity. SimpleKCC.Move adds
 * `Vector3.up * jumpImpulse` into KCCData.JumpImpulse, and
 * EnvironmentProcessor.SetDynamicVelocity then applies it as
 * `velocity += JumpImpulse / Rigidbody.mass`, having first zeroed the
 * existing velocity along that axis. NetPlayer's Rigidbody has mass 1, so the
 * impulse IS the take-off speed in m/s, exactly as PlayerMovement's
 * jumpSpeed is. The old 7 and 6 were therefore apexes of 1.225 m and 0.900 m:
 * the same game jumping 36% higher offline.
 *
 * TWO THINGS THAT FINDING LEAVES BEHIND, both worth knowing before touching
 * the networked jump:
 *
 *   - **The Rigidbody mass is load-bearing and invisible.** It divides the
 *     impulse, so setting it to anything but 1 silently changes the networked
 *     jump height and nothing else in the project. NetPlayer.Spawned warns if
 *     it is not 1, because a number that only matters through an addon's
 *     arithmetic should not be a number you have to remember.
 *   - **The impulse REPLACES the vertical speed rather than adding to it**,
 *     which is why protocol 12's pendingJump replaces the jump button's
 *     impulse instead of summing with it. That was reasoned out before this
 *     was read and it happens to be what the addon does anyway.
 */
public static class MoveTuning
{
    /// Top speed standing, m/s.
    public const float Speed = 5f;

    /// What crouching multiplies it by. Matches StanceSettings' crouched
    /// profile, and the crouch blend tree is built for the product: 3 m/s.
    public const float CrouchMultiplier = 0.6f;

    /// What holding walk multiplies it by. 5 x 0.32 is 1.60 m/s, which is
    /// the speed the walking clip itself travels -- so a walking body plays
    /// its walk clip at 1.00x, with nothing to correct.
    ///
    /// **This exists because half the blend tree was unreachable.** The tree
    /// has a walk ring and a run ring, the body had one speed, and at 60
    /// m/s^2 of acceleration it crossed the walk ring in a twentieth of a
    /// second -- so four of the eight standing clips were never seen for
    /// long enough to look at, and the four that were on screen were doing
    /// all the work. Chris asked for the walk after that was measured.
    ///
    /// A real walk is about 1.4 m/s, so this is a brisk one rather than a
    /// creep. It is deliberately the CLIP's speed and not a round number:
    /// the clip is the thing that cannot be retuned.
    public const float WalkMultiplier = 0.32f;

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

    /// Upward speed at take-off, m/s. Against RiseGravity this clears
    /// 1.29 m.
    ///
    /// The height is NOT free to retune downward, and that is the one thing
    /// to know here. TestArena's bunkers are 1.2 m tall, so the apex is what
    /// decides whether you can get on top of cover at all -- and at the old
    /// 7 m/s the apex was 1.225 m, clearing a bunker by two and a half
    /// centimetres. Nobody wrote that down and nothing enforces it, so a jump
    /// tuned a little lower would have quietly stopped you mounting cover,
    /// which reads as "the jump got worse" with no way to name it. 8.5 m/s
    /// against -28 leaves 9 cm of margin instead.
    public const float JumpSpeed = 8.5f;

    /// Gravity while going UP, m/s per second.
    ///
    /// Separate from the fall for the oldest reason in game feel: a symmetric
    /// arc is what a thrown rock does, and a jump is not a thrown rock. A
    /// person drives upward off the ground and then is simply falling, so the
    /// descent is the faster half -- and a symmetric jump reads as floating at
    /// the top however high or fast it is. Both bodies were symmetric at -20.
    public const float RiseGravity = -28f;

    /// Gravity while going DOWN, m/s per second. About 1.7x the rise, which
    /// is the usual range for this; far more reads as being yanked.
    ///
    /// It applies to every descent and not only to the back half of a jump,
    /// deliberately. Two kinds of falling with two different gravities would
    /// be a rule nobody could learn, and stepping off a ledge SHOULD feel the
    /// same as coming down from a jump. The visible consequence is that drops
    /// land harder: four metres now arrives at 19.6 m/s against 12.6. That is
    /// the intended half of it -- ViewMotion's landing dip reads peak fall
    /// speed, so drops acquired weight for free -- but it is also the number
    /// fall damage will be tuned against when it exists, so it is worth
    /// knowing that this is where it came from.
    public const float FallGravity = -48f;

    /// Gravity while going up with the jump button already released, m/s per
    /// second. This is what makes the jump height variable: let go early and
    /// the rise is cut short, hold it and you get the full arc.
    ///
    /// It is a THIRD GRAVITY rather than a velocity cut, and that choice is
    /// the whole of why this needed no new per-jump bookkeeping. The usual way
    /// to do a variable jump is to multiply the remaining upward velocity on
    /// the frame the button comes up, which is an instantaneous change -- a
    /// corner, the exact thing the gait work went out of its way to remove
    /// everywhere else, and visible as a hitch at the moment of release. More
    /// to the point it is not available over the wire at all: Simple KCC keeps
    /// its own vertical speed and the only ways in are an upward impulse,
    /// which cannot subtract, and the gravity. So gravity is the one lever
    /// both bodies share, and using it gives a continuous family of arcs -- the
    /// longer you hold, the higher you go, with no discrete cut point to feel.
    ///
    /// -72 makes the shortest jump a human can actually press about 0.74 m
    /// against the full 1.29 m. That is deliberately BELOW the 1.2 m bunkers:
    /// getting on top of cover now means committing to the jump, which is the
    /// point of having the choice at all.
    public const float CutGravity = -72f;

    /// How long the on-screen jump button reports itself held for, however
    /// briefly it was tapped, in seconds.
    ///
    /// This is the touch gate, and it lives in the INPUT layer on purpose: a
    /// tap on a screen button is short by nature, so without it every jump on
    /// a phone would be a cut one and the full height would be unreachable.
    /// Doing it here rather than by branching the simulation on the device
    /// means there is still exactly one jump rule, it needs nothing new on the
    /// wire -- NetInputCollector reads the same Held flag -- and a desktop
    /// player and a phone player holding the button get identical arcs.
    ///
    /// It only has to outlast the rise, which is JumpSpeed / -RiseGravity =
    /// 0.304 s; 0.35 gives a tap the whole of it with a little to spare.
    public const float TouchJumpHold = 0.35f;
}
