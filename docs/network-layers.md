# The network layers: what lives where, and what is on the wire

The quick reference for "which half of this do I change", and for "do I have
to bump the protocol". Written 2026-12-29, at **protocol 14**.

Two things share the word *layer* in this project and they have nothing to do
with each other. This document is about the **networking split**. The other
kind is Unity's physics layers — `Body` is layer 8 and `Hitbox` is layer 9,
in `TagManager.asset` — and the fact that `Body` is also 8 while the protocol
is also 8 is a coincidence that will stop being true the next time either
moves.

## The one rule

> The **rules** live in a plain `MonoBehaviour`. Only the **result** is
> networked, in a `NetworkBehaviour` beside it.

Everything below follows from that. The reason is Chris's standing decision
that a mechanic gets proved in `TestArena` first, and `TestArena` has no
`NetworkRunner` in it — so the component holding the rules has to work with
no networking present at all.

The second reason is rollback. Fusion re-runs past ticks on whoever predicts.
A plain field knows nothing about that, so anything that must survive a
re-run either has to be `[Networked]` or has to be **derived from scratch
every tick**. Most of this project chooses the second.

## "Net" in the name does not mean "on the wire"

Twelve files in `Scripts/Networking` start with `Net`. **Four** of them carry
networked state. The rest are ordinary components that happen to only make
sense when a session is running.

| Carries `[Networked]` state | Plain `MonoBehaviour` |
| --- | --- |
| `NetPlayer` | `NetAbilityBody` — an `IAbilityBody`/`ICharacterBody` adapter |
| `NetHealth` | `NetInputCollector` — gathers input for the tick |
| `NetMarker` | `NetLauncher` — starts and joins sessions |
| `NetAbilityLoadout` | `NetLobbyUI`, `NetPlayerHud`, `NetTestHud`, `NetTouchHud` — screens |

If you are changing one in the right-hand column, you are not changing the
wire format.

## The pairs

| The rules (plain, works in TestArena) | The wire (NetworkBehaviour) | What crosses |
| --- | --- | --- |
| `Health` | `NetHealth` | the points, and whether the body is out |
| `AbilityLoadout` + `Essence` | `NetAbilityLoadout` | the pool, which slots run, and that a cast happened |
| `Marker` + `ProjectileSim` | `NetMarker` | the shots in the air, and four counters |
| `PlayerMovement` + `PlayerStance` | `NetPlayer` (+ Simple KCC) | position and look, via the KCC itself |
| `PlayerInputReader` | `NetInputCollector` | nothing — it fills in `NetInput` |
| `IAbilityBody`: `PlayerAbilityBody` | `NetAbilityBody` | nothing — it is a seam, not a channel |
| `ICharacterBody`: `PlayerAbilityBody` | `NetAbilityBody` | nothing — presentation reads it |

The last two are the same idea one level down: **one piece of logic, an
adapter either side**. `AbilityLoadout`, `CharacterAnimator` and
`ViewPerspective` are each a single component used by both kinds of body, and
the only things that differ are the two adapters.

`ViewPerspective` is worth calling out as the pattern working: it moves the
camera out behind the shoulder for a blink or a jump, and it needed **nothing
on the wire at all**. It reads `ICharacterBody.IsGrounded` for airborne and
the loadout's cast counter for a blink, and both of those already arrive on
every machine. Where the camera sits is a fact about one screen, so two
machines disagreeing about it costs nothing.

## Everything on the wire today

This is the whole of it at protocol 14. If something is not in this section,
it is not synchronised, and two machines may disagree about it.

### State, per body

| Where | Property | Type | Why it travels |
| --- | --- | --- | --- |
| `NetPlayer` | `PreviousButtons` | `NetworkButtons` | so a press *edge* survives a re-simulated tick |
| `NetHealth` | `Points` | `float` | the host does the arithmetic |
| `NetHealth` | `Eliminated` | `bool` | read inside `FixedUpdateNetwork`, so it must roll back |
| `NetMarker` | `Shots` | `NetworkArray<Shot>` ×32 | the shots in the air |
| `NetMarker` | `NextFireTime` | `float` | when the trigger may go again |
| `NetMarker` | `FiredCount` | `int` | diagnostics — `NetTestHud`'s counters |
| `NetMarker` | `StruckCount` | `int` | diagnostics |
| `NetMarker` | `LandedCount` | `int` | diagnostics |
| `NetMarker` | `DroppedCount` | `int` | diagnostics |
| `NetAbilityLoadout` | `Available` | `float` | the essence pool |
| `NetAbilityLoadout` | `ActiveSlots` | `int` bitmask | which slots are running |
| `NetAbilityLoadout` | `Casts` | `int` | that a cast happened — added at 8 |
| `NetAbilityLoadout` | `CastSlot` | `int` | which one — added at 8 |
| `NetRespawn` | `RespawnTick` | `int` | the tick a body comes back on — added at 9 |
| `NetPlayer` | `PlanarVelocity` | `Vector3` | horizontal momentum — added at 10 |
| `NetPlayer` | `HeldWeapon` | `int` | which weapon slot is out — added at 11 |
| `NetPlayer` | `JumpCuttable` | `bool` | whether the rise in progress may be cut short by letting go of jump — added at 14. False for a rise an ability gave the body, so a blink is never cut by a button nobody pressed |

Position and look are **not** in this list because our code does not send
them: Simple KCC is a `NetworkBehaviour` and carries them itself.

`Shot` is three fields — `Origin`, `Velocity`, `FireTick` — and no more. A
trajectory is recomputed from them on every machine rather than being sent as
a position per tick.

### Input, per tick

`NetInput`, in `NetInput.cs`:

| Field | Type | Note |
| --- | --- | --- |
| `Move` | `Vector2` | |
| `LookDelta` | `Vector2` | degrees since the last tick; moves the view |
| `Aim` | `Vector2` | absolute pitch and yaw; what shooting uses |
| `Buttons` | `NetworkButtons` | the bits below |

Look is sent twice over on purpose. A delta drifts permanently when an input
is lost or re-simulated, which cost a client their aim — see the header of
`NetInput.cs` for the bug that proved it.

`NetButton` bit positions. **Append, never renumber:** a bit position *is*
the protocol, and an old client sending bit 3 meaning one thing to a new host
reading it as another produces no error at all.

| Bit | Button |
| --- | --- |
| 0 | `Fire` |
| 1 | `Crouch` |
| 2 | `Jump` |
| 3 | `Ability1` |
| 4 | `Ability2` |
| 5 | `Ability3` |
| 6 | `Ability4` |
| 7 | `SwapWeapon` |

## Which callback runs where

Getting this wrong is the usual cause of "it works for me and not for them".

| Callback | Runs on | Use it for |
| --- | --- | --- |
| `FixedUpdateNetwork` | the host, and a client **only** for bodies it has input authority over | simulation |
| `Render` | every machine, every body, every frame | copying networked state out for the HUD |
| `Update` / `LateUpdate` | every machine, every body, every frame | presentation |

The trap: a client runs **no** `FixedUpdateNetwork` for other players'
bodies. Anything that must be seen on every body — a health bar, an essence
meter, an ability effect — has to be driven from `Render`, `Update` or
`LateUpdate`. That is why `NetHealth` and `NetAbilityLoadout` both mirror in
`Render`, and why `CharacterAnimator` reads in `Update` and `AbilityEffects`
in `LateUpdate`.

`AbilityEffects` is the later of the two deliberately: it measures where the
body was against where it is, so everything that moves the body this frame
has to have finished first — `FixedUpdate` in `TestArena`, Fusion's `Render`
over the wire. `Update` would be a race that happens to work on the host.

### Presentation runs in a fixed order

Several components read the body to draw it, and they have to run in this
order. Most rely on Unity's default, which is arbitrary **across**
GameObjects. The three that ask for a place explicitly are the three that
read a transform another component wrote in the same callback: the two
dissolve drivers want the thing they are dissolving already moved, because
`_Origin` is a world position, and `ViewPerspective` wants the camera pivot
already placed.

| Order | Component | Callback | Why there |
| --- | --- | --- | --- |
| default | `CharacterAnimator` | `Update` | sets the pose parameters |
| default | `PlaceholderPose` | `LateUpdate` | bends the bones from them |
| default | `AbilityEffects` | `LateUpdate` | needs the body moved first |
| **90** | `BodyDissolve` | `LateUpdate` | writes `_Origin`, a world position, so the body must have moved first |
| **90** | `ViewCastHand` | `LateUpdate` | the same, for the hand, which hangs off the camera pivot |
| **100** | `ViewPerspective` | `LateUpdate` | needs the camera pivot placed first |
| — | `ViewMotion` | none — called by `ViewPerspective` | both want the same frame's velocity |

`ViewMotion` is the exception that proves the rule: it has no callback at all.
It computes the step bob, the landing dip and the strafe roll, and
`ViewPerspective` calls its `Tick` and adds the result, because both of them
want the same frame's velocity and both want to write the same transform.
Giving it its own `LateUpdate` would mean a second execution order to keep in
step with the first. This is the same reasoning as `NetPlayer` calling
`AbilityLoadout.Simulate` from its own tick: **the one that owns the thing
owns the order.**

`ViewPerspective` carries `[DefaultExecutionOrder(100)]` because it
sphere-casts from the camera pivot, and the pivot is written in `LateUpdate`
by somebody else — `PlayerLook` offline, `NetPlayer` over the wire. At the
default order, which of the two ran first would be a coin toss, and losing it
means casting from where the pivot was last frame. That does not look like a
race; it looks like the camera snagging on walls while you turn.

It is the only execution order set anywhere in the project. If a second one
is ever needed, add it to this table rather than to a comment.

Inside `FixedUpdateNetwork`, read the **networked** value and never the
mirrored plain one. `NetHealth.IsOut` exists for exactly this: `Health` is
mirrored in `Render` and never rolls back, so a client re-running an old tick
would get today's answer to a question about the past.

## Do I have to bump the protocol?

**Yes** if you touch any of these:

- any field of `NetInput`, or its order or types;
- any `NetButton` value — adding, removing, reordering, renumbering;
- any `[Networked]` property — adding, removing or reordering;
- the tick rate;
- **simulation that both sides must agree on**: a teleport's distance, a
  movement speed, gravity, when a trigger may fire. A client predicts, so a
  prediction that disagrees with the host is a rubber-band, not an error.

**No** for anything one machine decides alone: HUD, menus, colours, the
catalogue, editor tooling, effects, animation, the hit-zone view, where the
camera sits.

A worked example of **no**, because it looks like it should be a yes.
`ViewPerspective` pulls the camera out behind your shoulder when you are
airborne -- it did it for a blink too until 2026-12-29, when the blink moved
to `ViewCastHand`, a hand thrown across the first-person view -- and it also
changed `NetPlayer.Spawned` — your own body now rests as a
shadow instead of being switched off. That touches a `NetworkBehaviour`, a
spawn path and what is drawn on every machine, and it still needs no bump:
`Spawned` is not a tick, no `[Networked]` property moved, and nothing a client
predicts came out differently. Two machines disagreeing about where a camera
is costs nothing, because neither one ever asks the other.

The guard is `NetVersion.Session()`, which appends `#p10` to the session name,
so builds on different protocols are simply in different rooms and never meet.
That is deliberately the mechanism with no Photon API to get wrong. Photon's
own app version is still not set — see known risk 7.

Bumping costs nothing during development. Forgetting costs a day chasing a
desync. **Bump freely.**

## The history

| Protocol | What changed |
| --- | --- |
| 2 | shooting: `NetworkArray<Shot>` and `NextFireTime` |
| 3 | `NetInput.Aim` — the host was rebuilding a client's aim from deltas, and it drifted |
| 4 | `NetMarker`'s four diagnostic counters |
| 5 | `ProjectileSim.TryFire` stopped doubling the first shot of a burst — layout untouched, simulation changed |
| 6 | abilities: three new `NetButton` bits, two new values per body |
| 7 | a body that is out stops acting — layout untouched, tick behaviour changed on both sides |
| 8 | `Casts` and `CastSlot`, so a machine that did not simulate a cast can still draw it |
| 9 | `NetRespawn`: bodies come back a few seconds after going out, and falling out of the world counts as going out |
| 10 | bodies have mass — `PlanarVelocity`, and acceleration instead of instant speed — and both bodies finally crouch at the same speed |
| 11 | you can hold something other than the gun — `HeldWeapon`, plus `SwapWeapon` at bit 7. A katana does not fire, so which weapon is out changes what a tick does |
| 12 | a blink is aimed and leaves you moving. **Nothing new on the wire** — no bit, no field, no property. It bumps because where a blink puts you is a different function of the same input, and movement is predicted, so two peers disagreeing would rubber-band on every cast |
| 13 | the jump arc. Nothing new on the wire either. Gravity is asymmetric (−28 up, −48 down, was a symmetric −20) and both bodies take off at 8.5 m/s — the networked one was at 6 and jumped 0.90 m against the offline 1.23 m, which is the discrepancy `MoveTuning` used to say was unverified |
| 14 | variable jump height — let go early and the rise is cut short by a third gravity. One new `[Networked]` bool, `JumpCuttable`, which keeps an ability-given rise out of the cut |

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

Also deferred, and for a stated reason: **a client does not predict its own
casts.** `AbilityLoadout`'s state lives in plain fields, so a predicting
client would re-spend essence on every re-simulation and never put it back.
The host simulating alone is correct with no rollback support; what it costs
is a round trip before your own teleport moves you. Fixing it means making
the loadout's state `[Networked]` and rollback-aware, which is a job to do on
purpose rather than by accident.

## Where the long versions are

`CLAUDE.md` has the reasoning in full: **Over the wire** (shooting),
**Abilities over the wire**, **What a cast looks like**, and **Known risks**.
`NetVersion.cs` carries the bump rules and a paragraph per protocol. This
document is the index to those, not a replacement.
