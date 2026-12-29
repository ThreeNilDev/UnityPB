# The network layers: what lives where, and what is on the wire

The quick reference for two questions: **which half of this do I change**, and
**do I have to bump the protocol**. Written 2026-12-29, at **protocol 9**.
Ways to make the arrangement simpler are at the end, under
[Options from here](#options-from-here).

("Layer" here means the split between game rules and networking. It has
nothing to do with Unity's physics layers, `Body` and `Hitbox`.)

## The short version

1. A player presses something. `NetInputCollector` packs it into a `NetInput`,
   and Fusion sends one per tick to the host.
2. **The host decides.** It runs the real rules for every body: movement,
   shots, damage, abilities.
3. **Your own machine guesses ahead** for your own body, so moving and
   shooting feel instant. When the host's answer arrives, Fusion rewinds your
   body to it and replays your recent inputs on top.
4. **Everyone else's body is only drawn**, from what the host sent.

| | Host | Client, own body | Client, other bodies |
| --- | --- | --- | --- |
| Movement and look | decides | guesses ahead | drawn |
| Shots in the air | decides | guesses ahead | drawn |
| Damage, health and respawning | decides | waits to be told | waits to be told |
| Ability casts | decides | waits to be told | waits to be told |
| Speed and jump boosts from abilities | decides | re-applied locally, because movement is guessed | not needed |

### The words used below

| Word | Meaning |
| --- | --- |
| tick | one fixed step of the simulation, numbered the same on every machine |
| state authority | the machine whose answer counts: always the host here |
| input authority | the machine whose player drives this body |
| proxy | a body on a machine that is neither: somebody else's body, on a client |
| predict | simulate your own body before the host has answered |
| re-simulate | rewind to the host's answer and run the ticks since then again |
| mirror | copy a networked value into the plain component, so a HUD can read it |

## The one rule

> The **rules** live in a plain `MonoBehaviour`. Only the **result** is
> networked, in a `NetworkBehaviour` beside it.

For example, `Health` works out what a headshot costs and has never heard of
Fusion. `NetHealth` sits beside it, and sends the number it came up with.

There are two reasons:

- **`TestArena` has no networking in it.** Chris's standing decision is that a
  mechanic gets proved there first, so the component holding the rules has to
  work with no `NetworkRunner` present.
- **Re-simulation.** Fusion can only rewind `[Networked]` values. A plain
  field keeps whatever it last held, so a tick that is run twice would, say,
  spend essence twice. There are three safe choices for a value used in a
  tick:
  1. make it `[Networked]`, so Fusion rewinds it (`NextFireTime`);
  2. work it out from scratch every tick, so there is nothing to rewind (the
     ability speed boost, a shot's position);
  3. only ever change it on the host, which never re-simulates (`Health`,
     `Essence`).

## "Net" in the name does not mean "on the wire"

Thirteen files in `Scripts/Networking` start with `Net`. **Six** of them define
what is sent: five carry state from the host, and `NetInput` carries input to
it. The other seven are ordinary components that only make sense while a
session is running.

| Defines what is sent | Plain `MonoBehaviour` |
| --- | --- |
| `NetPlayer` | `NetAbilityBody` — an `IAbilityBody`/`ICharacterBody` adapter |
| `NetHealth` | `NetInputCollector` — gathers input for the tick |
| `NetMarker` | `NetLauncher` — starts and joins sessions |
| `NetAbilityLoadout` | `NetLobbyUI`, `NetPlayerHud`, `NetTestHud`, `NetTouchHud` — screens |
| `NetRespawn` | |
| `NetInput` — the input struct and its button bits | |

Changing something in the right-hand column does not change the *format*. It
can still need a bump if it changes what a tick does: `NetAbilityBody` moves
the body, for instance. See the bump rules below.

## The pairs

| The rules (plain, works in TestArena) | The wire (NetworkBehaviour) | What crosses |
| --- | --- | --- |
| `Health` | `NetHealth` | the points, and whether the body is out |
| `AbilityLoadout` + `Essence` | `NetAbilityLoadout` | the pool, which slots run, and that a cast happened |
| `Marker` + `ProjectileSim` | `NetMarker` | the shots in the air, and four counters |
| `PlayerMovement` + `PlayerStance` | `NetPlayer` (+ Simple KCC) | position and look, via the KCC itself |
| `PlayerInputReader` | `NetInputCollector` (plain) | the player's input, as `NetInput` |

`PlayerMovement` and `NetPlayer` are the one pair that does **not** share its
rules: movement was rewritten on Simple KCC rather than ported. A change to
how movement feels has to be made in both.

`NetRespawn` has no plain twin. It is a stopgap that sends the tick a body
comes back on, until rounds take that decision over.

There is one more pair, and it sends nothing. An ability needs to ask its body
questions ("are you grounded?") and tell it things ("move here"), and the two
kinds of body are built from different components. So `AbilityLoadout` and
`CharacterAnimator` talk to an interface, and each kind of body has its own
translator behind it:

| Interface | Who uses it | In `TestArena` | In `NetworkArena` |
| --- | --- | --- | --- |
| `IAbilityBody` | abilities | `PlayerAbilityBody` | `NetAbilityBody` |
| `ICharacterBody` | the animator | `PlayerAbilityBody` | `NetAbilityBody` |

If an ability behaves differently in the two scenes, look in those two files
first, not in the ability.

## Everything on the wire today

This is everything our own code sends at protocol 9. If something is not here,
it is not synchronised, and two machines may disagree about it. The one thing
sent that is not ours is position and look, which Simple KCC sends itself.

Fusion sends only what changed, so **how often a value changes matters more
than how many values there are**. That is the last column.

### State, per body

| Where | Property | Type | Why it travels | Changes |
| --- | --- | --- | --- | --- |
| `NetPlayer` | `PreviousButtons` | `NetworkButtons` | to tell a new press from a held button, even on a tick that is run again | on press or release |
| `NetHealth` | `Points` | `float` | the host does the arithmetic | when hurt, healed or respawned |
| `NetHealth` | `Eliminated` | `bool` | asked inside a tick, so it must rewind | on going out or coming back |
| `NetMarker` | `Shots` | `NetworkArray<Shot>` ×32 | the shots in the air | twice per shot |
| `NetMarker` | `NextFireTime` | `float` | when the trigger may go again | once per shot |
| `NetMarker` | `FiredCount`, `StruckCount`, `LandedCount`, `DroppedCount` | `int` ×4 | diagnostics only, for `NetTestHud` | per shot |
| `NetAbilityLoadout` | `Available` | `float` | the essence pool | **every tick while refilling** |
| `NetAbilityLoadout` | `ActiveSlots` | `int` bitmask | which slots are running | on start or stop |
| `NetAbilityLoadout` | `Casts` | `int` | that a cast happened, so it can be drawn | once per cast |
| `NetAbilityLoadout` | `CastSlot` | `int` | which slot it came from | once per cast |
| `NetRespawn` | `RespawnTick` | `int` | the tick a body comes back on, for the countdown | twice per death |

`Shot` is three fields: `Origin`, `Velocity` and `FireTick`. Where the ball is
now is worked out from those on every machine, so a shot in mid-air costs
nothing to send.

### Input, per tick

`NetInput`, in `NetInput.cs`:

| Field | Type | Note |
| --- | --- | --- |
| `Move` | `Vector2` | |
| `LookDelta` | `Vector2` | degrees since the last tick; moves the view |
| `Aim` | `Vector2` | absolute pitch and yaw; what shooting uses |
| `Buttons` | `NetworkButtons` | the bits below |

Look is sent twice, for two jobs. `LookDelta` ("turned 3 degrees right") turns
the body. `Aim` ("facing 47 degrees") is what a shot uses. Shots cannot use
the running total of the deltas, because one lost input leaves the host's
total different from yours, and it is the host's cast that does the damage.
That bug cost a client most of its hits; the header of `NetInput.cs` has the
story. Option 2 below would remove the duplication.

`NetButton` bit positions. **Add new ones at the end, never renumber.** Only the
bit number is sent, not the name. If an old build's bit 3 means "jump" and a
new build's means "ability", nothing errors; the wrong thing simply happens.

| Bit | Button |
| --- | --- |
| 0 | `Fire` |
| 1 | `Crouch` |
| 2 | `Jump` |
| 3 | `Ability1` |
| 4 | `Ability2` |
| 5 | `Ability3` |
| 6 | `Ability4` |

## Which callback runs where

Getting this wrong is the usual cause of "it works for me and not for them".

| Callback | Runs on | Use it for |
| --- | --- | --- |
| `FixedUpdateNetwork` | the host, and a client **only** for bodies it has input authority over | simulation |
| `Render` | every machine, every body, every frame | copying networked state into the plain components |
| `Update` / `LateUpdate` | every machine, every body, every frame | drawing: animation, effects, HUD |

**Trap 1: a client runs no `FixedUpdateNetwork` for other players' bodies.**
Anything that must be seen on every body — a health bar, an essence meter, an
ability effect — has to be driven from `Render`, `Update` or
`LateUpdate`. That is why `NetHealth` and `NetAbilityLoadout` both mirror in
`Render`, and why `CharacterAnimator` reads in `Update` and `AbilityEffects`
in `LateUpdate`.

`AbilityEffects` uses `LateUpdate` because it compares where the body was with
where it is, so it has to run after everything that moves the body.

**Trap 2: inside `FixedUpdateNetwork`, read the networked value, never the
mirrored copy.** The mirrored copy only knows the latest answer, and a client
re-running an old tick needs that tick's answer. So a tick asks
`NetHealth.IsOut`, not `Health.IsEliminated`.

### Three gaps in the code today

Found by reading the code on 2026-12-29, not by playing it. The first two are
the traps above; the third is separate.

- **Other players never look crouched on a client** (trap 1).
  `NetPlayer.IsCrouching` is a plain field set in `FixedUpdateNetwork`, so on
  a client it stays false for everybody else, and the animator reads it.
  `PreviousButtons` already carries the crouch button to every machine, so the
  animator's `Stance` can read that instead: nothing new on the wire.
- **A client's ability boosts use mirrored values** (trap 2). `ApplyScales`
  reads the loadout's own running flags and `Health.IsEliminated`, both
  mirrored in `Render`. The effect should be small, a brief correction as a
  surge starts or ends. Loading `ActiveSlots` just before the call, and asking
  `NetHealth.IsOut`, closes it.
- **A tick whose input goes missing is skipped whole.**
  `NetPlayer.FixedUpdateNetwork` returns when `GetInput` fails, so gravity,
  essence refill and ability timers pause on the host for that tick too.
  Photon's advice is to [reuse the last good
  input](https://doc.photonengine.com/fusion/current/manual/network-input).

## Do I have to bump the protocol?

Ask two questions. **Did what is sent change? Did what a tick does change?**
If either is yes, bump.

**Yes** if you touch any of these:

- any field of `NetInput`, or its order or types;
- any `NetButton` value — adding, removing, reordering, renumbering;
- any `[Networked]` property — adding, removing or reordering;
- the tick rate. Fusion's config file is not in git (it comes with the SDK,
  and `Assets/Photon` is ignored), so a change to it shows up in no diff;
- **simulation that both sides must agree on**: a teleport's distance, a
  movement speed, gravity, when a trigger may fire. A client predicts, so a
  prediction that disagrees with the host is a rubber-band, not an error.

**No** for anything one machine decides alone: HUD, menus, colours, the
catalogue, editor tooling, effects, animation, the hit-zone view.

The guard is `NetVersion.Session()`, which appends `#p9` to the session name,
so builds on different protocols are in different rooms and never meet. There
is no error message: if two builds cannot see each other, compare the protocol
number on the two screens first. Photon's own app version is still not set —
see known risk 7.

Bumping costs nothing during development. Forgetting costs a day chasing a
desync. **Bump freely.**

## The history

| Protocol | What changed |
| --- | --- |
| 1 | movement, look, jump and crouch |
| 2 | shooting: `NetworkArray<Shot>` and `NextFireTime` |
| 3 | `NetInput.Aim` — the host was rebuilding a client's aim from deltas, and it drifted |
| 4 | `NetMarker`'s four diagnostic counters |
| 5 | `ProjectileSim.TryFire` stopped doubling the first shot of a burst — layout untouched, simulation changed |
| 6 | abilities: three new `NetButton` bits, two new values per body |
| 7 | a body that is out stops acting — layout untouched, tick behaviour changed on both sides |
| 8 | `Casts` and `CastSlot`, so a machine that did not simulate a cast can still draw it |
| 9 | `NetRespawn`: bodies come back a few seconds after going out, and falling out of the world counts as going out |

5 and 7 are the ones worth remembering: **neither changed a single byte of
the layout**, and both still needed a bump, because what a tick *does*
changed on both sides.

## Not over the wire yet

`NetworkArena` has no match layer at all. None of this exists there:

- rounds, the round clock, teams, the roster, win conditions, score;
- stances (crouch is a *button*, not a stance) and cover;
- bots;
- splats from shots a machine did not simulate;
- a refused cast — a client cannot tell one from latency.

The `NetPlayer` prefab has no `Combatant`, no `Team` and no
`EliminationHandler`, which is why `TeamId.None` applies and anybody can
eliminate anybody.

Respawning **is** in, as of protocol 9, and is deliberately not rounds:
`NetRespawn` waits a few seconds and puts the body back. When rounds arrive
they take that decision over.

Also deferred on purpose: **a client does not predict its own casts.** You
press teleport, the host hears it, the host moves you, and you find out one
round trip later. That is because `AbilityLoadout` keeps its state in plain
fields, which Fusion cannot rewind, so a predicting client would spend the
same essence again on every re-simulation. Option 3 below is the way out.

## Options from here

**The starting point is sound, and keeping it is a real option.** Host
decides, client guesses its own movement and shots, and a small set of values
is sent. There are no RPCs, and essence is the only value of ours that changes
every tick. What grows is the number of *pairs*: each new system adds a plain
component, a networked twin, and copying between them. "Simpler" here means fewer values sent, fewer
code paths, and fewer twins.

| # | Option | What gets simpler | What it costs | Bump | Verdict |
| --- | --- | --- | --- | --- | --- |
| 0 | Leave it | nothing | own casts stay a round trip late | no | fine until abilities feel slow |
| 1 | Send essence as "this much, at this tick" | the only value that changes every tick stops doing so | `Essence` needs to be told the tick | yes | **do, with 3** |
| 2 | Send where you are looking, once | one input field, one warning and one long explanation go | the collector has to own the look angle | yes | **do first** |
| 3 | Load, run, save | one ability path instead of two, and casts feel instant | more values, though they rarely change | yes | **do before adding many abilities** |
| 4 | Let the editor check the wire format | nobody has to remember to compare tables | a small editor script | no | worth it |
| 5 | Remove the four shot counters | four values and part of `NetTestHud` go | lose the tool that found the hitbox bug | yes | later, before release |
| 6 | Run `TestArena` on Fusion too | the twins go altogether | **gives up the un-networked `TestArena`** | yes | not now |

### 1. Essence as an amount and a tick

Essence refills at a steady rate, so "60 at tick 5000" is enough for any
machine to work out the rest. It would be written only when something is
spent, or when the ceiling or the refill rate changes. Shots and the round
clock already work this way: **derived, never accumulated.**

### 2. One look value instead of two

`NetInputCollector` would keep the player's pitch and yaw itself, clamped, and
send only that. `NetPlayer` calls `SetLookRotation(Aim)` in place of
`AddLookRotation(LookDelta)`. `LookDelta` and `WarnIfAimHasDrifted` can then be
deleted, because with no running total there is nothing to drift. Photon's
[input guide](https://doc.photonengine.com/fusion/current/manual/network-input)
sends a running total in the same way, and notes that the camera can read it
every frame, so looking round need not wait for a tick.

Two things to get right. `Aim` is read back *from* the body today, so swapping
the call alone would leave the view frozen; the collector has to own the angle
first. And when the host turns a body, as `NetRespawn` does, the collector
has to be told, or the next input turns it straight back.

### 3. Load, run, save

This is the answer to "how do I predict a plain component without making it a
`NetworkBehaviour`". Every tick, on the host and on the owning client alike:

```
loadout.WriteState(State);       // load: Fusion has already rewound State
loadout.Simulate(presses, ...);  // run: the same rules TestArena uses
State = loadout.ReadState();     // save
```

A re-run tick starts from the right values, so essence cannot be spent twice.
`AbilityLoadout` stays plain and `TestArena` does not change. The client's
separate `ApplyScales` path goes, which also closes the second of the three
gaps above, and your own teleport moves you at once.

What it needs: the state must be *complete*, so the time left on each slot has
to be sent as well (as an end tick, which changes only on a cast). Health
costs such as the surge's 15 must stay host-only, as damage is now. And the
client will sometimes guess wrong, and be corrected.

It is also the pattern to use for the next system that needs prediction.

### 4. Let the editor check the wire format

An editor script can list every `[Networked]` property, `NetInput` field and
`NetButton` value, and compare that with a saved copy. If they differ and
`Protocol` has not moved, it warns. It could write the tables in this document
too. It cannot see a change in *behaviour*, such as 5 and 7 in the history, so
the second bump question still needs a person.

### 5. Remove the shot counters

Do not hide them behind `#if DEVELOPMENT_BUILD` instead. A development build
and a release build would then have different layouts under the same protocol
number, which is exactly what the number exists to prevent.

### 6. Run `TestArena` on Fusion too

Fusion has a [single-player
mode](https://doc.photonengine.com/fusion/current/manual/network-runner) that
makes no connection to Photon. With it, each system could be one
`NetworkBehaviour` used in both scenes. It is the biggest simplification on
this list and the only one that **reverses a standing decision**: `TestArena`
would stop working without the SDK, every plain component would be rewritten,
and proving a mechanic would mean dealing with Fusion from the first line.
Worth asking again only if the match layer turns out to need many more twins.

### Looked at, and not worth doing

- **Copying values only when they change**, with Fusion's `OnChangedRender`,
  instead of every frame in `Render`. It saves a handful of assignments per
  body, and it [does not fire when a body first
  spawns](https://doc.photonengine.com/fusion/current/manual/data-transfer/change-detection),
  so the first copy would still have to be done by hand.
- **Dropping `Eliminated`** because zero points means out. True today, but the
  planned downed state needs the two kept apart.
- **Letting each client decide its own hits**, or Fusion's shared mode. Less
  code, but it gives up the host having the final say on damage.

### Keeping the next systems small

Rounds and teams are next, and they decide how big this gets.
Before adding a `[Networked]` value, ask in this order:

1. Can every machine work it out from something already sent? Do not send it.
2. Is it a clock? Send the tick it starts or ends on, not the time left, as
   `RespawnTick` does.
3. Did something happen that others must *see*? Send a counter, like `Casts`.
4. Otherwise send the result, and only the host writes it.

By those rules the whole round system could be about four values: the round's
start tick, its number, its phase and the score. It belongs on one shared
object, not on every body.

## Where the long versions are

`CLAUDE.md` has the reasoning in full: **Over the wire** (shooting),
**Abilities over the wire**, **What a cast looks like**, and **Known risks**.
`NetVersion.cs` carries the bump rules and a paragraph per protocol. This
document is the index to those, not a replacement.
