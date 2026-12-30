/*
 * The protocol version: what makes two builds willing to play together.
 *
 * Set now, before there is any networking, because the thing it protects
 * against is easy to cause and very hard to recognise. Tick input is packed
 * into a compact binary struct — NetInput and NetButtons in PR 2 — so a bit
 * position *is* the protocol. If an older client sends bit 3 meaning "use
 * ability 1" and a newer host reads bit 3 as "use ability 2", nothing errors:
 * both machines are happy and the game simply misbehaves, differently for
 * each player. That is the worst class of bug this project can have.
 *
 * The fix is not to make renumbering safe. It is to stop mismatched builds
 * from meeting at all, and then renumbering is merely a rebuild.
 *
 * Two ways it is applied, and the first one needs no Photon API:
 *
 *   1. The session name carries the version, via Session() below. Fusion
 *      matches players by session name, so "unitypb-dev#p1" and
 *      "unitypb-dev#p2" are simply different rooms and an old build cannot
 *      find a new one. This works with the single SessionName field
 *      NetLauncher already sets, which is why it is the primary guard: there
 *      is no API here to get wrong.
 *   2. Photon's own app version, once the SDK is imported. Belt and braces,
 *      and it also segregates the matchmaking lobby rather than just the
 *      room. Deliberately NOT written yet: the Fusion SDK is not in the
 *      project, so the call would be from memory, and known risk 7 in
 *      CLAUDE.md says not to do that. Plumb it when the SDK lands and
 *      verify it against the real API.
 *
 * WHEN TO BUMP Protocol. Any change to what goes over the wire or how a tick
 * is simulated, specifically:
 *
 *   - adding, removing, reordering or renumbering anything in NetButton;
 *   - changing the fields of NetInput, or their order or types;
 *   - adding, removing or reordering [Networked] properties;
 *   - changing the tick rate;
 *   - changing simulation that both sides must agree on — Teleport's
 *     distance, the gravity constant, a movement speed — because a
 *     prediction that disagrees with the host is a rubber-band, not an
 *     error.
 *
 * Not needed for anything a single machine decides on its own: HUD, menus,
 * colours, the catalogue, editor tooling.
 *
 * Bumping costs nothing during development, where everyone rebuilds anyway.
 * Forgetting to bump costs a day of chasing a desync. So bump freely.
 *
 * For what is actually on the wire right now -- every [Networked] property,
 * every NetInput field, every NetButton bit, in one table -- see
 * docs/network-layers.md. Keep it in step when you bump.
 */
public static class NetVersion
{
    /// Incremented, never reused. See the rules above for when.
    ///
    /// 2: shooting. NetMarker adds a NetworkArray<Shot> and a NextFireTime
    /// to the player, and NetButton.Fire is consumed where it previously went
    /// nowhere. Two of the listed reasons at once -- new [Networked]
    /// properties, and simulation both sides must agree on, since the shooter
    /// predicts its own fire and the spread is derived from the tick.
    ///
    /// 3: NetInput gains Aim, the shooter's absolute pitch and yaw. The host
    /// used to rebuild a client's aim by summing look deltas, which drifts
    /// and never heals, so a client's shots went where the host thought it
    /// was pointing. A changed NetInput is a changed wire format whatever
    /// else it is.
    ///
    /// 4: NetMarker gains four counters as [Networked] state, so the shooter
    /// can be asked how many shots the host agrees it fired. Diagnostic
    /// rather than gameplay, but it is still state on the wire and a peer
    /// without it would read the layout wrong.
    ///
    /// 5: ProjectileSim.TryFire stops opening every burst with a doubled
    /// shot. The wire layout is untouched, but when the trigger may fire is
    /// simulation both machines run -- the shooter predicts its own fire --
    /// so a peer on protocol 4 would predict a second shot the host never
    /// took.
    ///
    /// 6: abilities. NetButton gains three new bits for the extra ability
    /// slots (and bit 3, the old single "Ability", is now slot 1), and
    /// NetAbilityLoadout adds two [Networked] values per body. Both halves
    /// of that are a changed wire format: a peer on 5 would neither send
    /// the new button bits nor find the new state where this one looks.
    ///
    /// 7: a body that is out stops acting. The wire layout is untouched —
    /// NetHealth's Eliminated was already [Networked] and is only being read
    /// — but what a tick *does* changed on both sides: NetPlayer blanks an
    /// out body's move and buttons, and NetMarker refuses its trigger. A peer
    /// on 6 would keep predicting a dead body walking and shooting while the
    /// host had already stopped it, which is the rubber-band the rules above
    /// describe rather than an error anyone would see reported.
    ///
    /// 8: a cast says so on the wire. NetAbilityLoadout adds two [Networked]
    /// values -- a counter of casts and the slot the last one came from -- so
    /// that a machine which did not simulate the cast can still draw it. Two
    /// new [Networked] properties is a changed layout outright: a peer on 7
    /// would look for the running mask where this one keeps the counter.
    ///
    /// Nothing about the simulation moved. The values are written by the host
    /// after the fact and read only by AbilityEffects and CharacterAnimator,
    /// neither of which can touch the simulation. It is on this list because
    /// the layout rule is about bytes, not about intent.
    ///
    /// 9: bodies come back. NetRespawn adds one [Networked] value, the tick a
    /// body returns on, so a client can draw the countdown rather than
    /// staring at a corpse. A new [Networked] property is a changed layout.
    ///
    /// The simulation changed too, and more than the layout did: an
    /// eliminated body is now moved and healed by the host a few seconds
    /// later, and a body below the floor is eliminated rather than falling
    /// for ever. A peer on 8 would go on predicting a body lying where it
    /// died while the host had already stood it up somewhere else.
    ///
    /// 10: bodies have mass, and the two of them crouch at the same speed.
    /// Both halves are simulation, and the first is also a changed layout.
    ///
    /// Movement was `velocity = direction * speed` on both bodies: full speed
    /// on the first frame, dead stop on release, no mass at any point. It now
    /// travels toward that target at a fixed rate, which means the move
    /// depends on how fast the body already was -- so horizontal velocity is
    /// simulation state and NetPlayer carries it as one new [Networked]
    /// property. A peer on 9 would compute a body's position from the input
    /// alone and disagree with the host for the first tenth of a second of
    /// every start and stop, which is most of what moving consists of.
    ///
    /// The crouch speed is the plainer half: NetPlayer multiplied by 0.5 while
    /// StanceSettings used 0.6, so the same game crouched at 2.5 m/s online
    /// and 3 offline. Both now read MoveTuning, which exists so that this
    /// class of bug needs one edit rather than an audit.
    ///
    /// 11: you can be holding something other than the gun. Both halves --
    /// a new input bit and a new [Networked] property -- and the second is
    /// the one that matters.
    ///
    /// NetButton gains SwapWeapon at bit 7, appended rather than tidied in.
    /// NetPlayer gains the held slot, because which weapon is out decides
    /// whether the trigger does anything at all -- a katana does not fire --
    /// and that is a question the host answers every tick. It cannot be
    /// derived from the input either, since it is the running total of every
    /// swap ever pressed, and an accumulated value is not a shared value.
    /// That rule is written up under the aim bug and this is the same shape:
    /// a peer on 10 would keep firing a sword, or stop firing a gun, with
    /// nothing on either machine to say which of them was wrong.
    ///
    /// 12: a blink is aimed and leaves you moving. Nothing new on the wire at
    /// all -- no bit, no property, no field -- and it bumps anyway, because
    /// this is the fourth reason in the list above and Teleport's distance is
    /// the example given for it. Where a blink puts you is now a different
    /// function of the same input: airborne it goes up blended with the way
    /// you are pressing rather than straight up, and the arrival is handed a
    /// velocity instead of being stopped dead. Movement is predicted, so two
    /// peers disagreeing about either would be a rubber-band on every cast,
    /// not an error anybody could read.
    ///
    /// 13: the jump arc. Nothing new on the wire again, and two reasons from
    /// the list at once: gravity is in it by name, and the jump height is a
    /// movement number. Both bodies now rise at -28 and fall at -48 instead of
    /// a symmetric -20, and both take off at 8.5 m/s.
    ///
    /// The take-off number is the interesting half. The two bodies had 7 and 6
    /// and nobody knew whether that was one jump or two, because Simple KCC
    /// takes an impulse where PlayerMovement takes a velocity. Disassembling
    /// the addon settled it: the impulse is divided by the Rigidbody mass,
    /// which is 1, so they were two different jumps -- 1.225 m against 0.900 m.
    /// See MoveTuning for the whole of it.
    ///
    /// 14: the jump height is variable -- let go early and the rise is cut
    /// short. One new [Networked] bool, JumpCuttable, which is what keeps the
    /// teleport out of the cut: a blink hands the body an upward velocity and
    /// nobody is holding jump when it lands, so without it every upward blink
    /// would be cut by a button the player had no reason to touch. It cannot
    /// be derived, because "did THIS rise start with the jump button" is a
    /// fact about a past tick. The cut itself is a third gravity rather than a
    /// velocity cut, which is also the only form Simple KCC can express.
    public const int Protocol = 14;

    /// A session name nobody on another protocol can find. Keep every
    /// StartGameArgs.SessionName going through here rather than passing a
    /// bare name, or the guard is not on.
    public static string Session(string name) => $"{name}#p{Protocol}";

    /// For a build's own UI and for logs, so a mismatch is readable in a
    /// screenshot rather than being guessed at from behaviour.
    public static string Label => $"protocol {Protocol}";
}
