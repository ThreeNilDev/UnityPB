# UnityPB

An original multiplayer team FPS in Unity 6, inspired by the *feel* of
Shadowrun (2007): round-based team combat where guns mix with magic and tech
abilities.

It must stay original — no names, characters, races, art, maps or text from
Shadowrun. The one standing exception is the catalogue menu, which shows the
source's ability and weapon names as development placeholders; every entry
carries the original name to swap in, and they go before anything ships.

**The domain language is paintball** (`Paintball`, `Marker`, `SplatManager`)
because most of `Gameplay/` came from an earlier single-player paintball
project. Renaming it is a real refactor, not a rename — GUIDs, serialised
field names and a misspelled folder all hang off it. See `CLAUDE.md`.

## Requirements

- **Unity 6000.3.9f1** (6.3 LTS), built-in render pipeline
- New Input System only (`activeInputHandler: 1`)
- Packages: Input System 1.14.2, uGUI 2.0.0+, AI Navigation 2.0.10

## Setup

Everything in `Assets/_Project/Scenes/` is **generated from code** by
`[InitializeOnLoad]` editor builders, and committed. After cloning you can
play straight away; rebuild any time from the Tools menu.

| Menu item | Builds |
| --- | --- |
| **Tools > UnityPB > Rebuild Menu** | `Menu.unity`, the front screen (build index 0) |
| **Tools > UnityPB > Rebuild Test Arena** | `TestArena.unity`, plus the shared settings assets and body prefabs |
| **Tools > UnityPB > Rebuild Network Arena** | `NetworkArena.unity` and the `NetPlayer` prefab (needs the Fusion SDK) |

`TestArena` is where a mechanic is proved before it is asked to survive a
wire, so build it first: it generates `Marker.asset`, `DamageSettings.asset`,
the character Avatar and the clip override controller, which the network
arena then *loads* rather than creating.

Two toggles, both checked menu items that survive a rebuild:

- **Tools > UnityPB > Spawn Bots** — off by default. With one team on the
  field `RoundManager` drops into **free roam**: no winner check, no round
  end, and an elimination respawns you.
- **Tools > UnityPB > Humanoid Bodies** — on by default. Off goes back to the
  capsule body. That is the escape hatch, not the intended look.

## The three scenes

A build boots into `Menu.unity` and offers PLAY OFFLINE, PLAY ONLINE and
QUIT. `Core/SceneFlow` is the only place that knows the scene names, and it
moves between them by **name, never by build index** — an index is a position
in a list three builders write to.

| Scene | What it is |
| --- | --- |
| `Menu` | The front screen. Index 0, claimed by `MenuBuilder`. |
| `TestArena` | Offline. The full game: stances, cover, rounds, bots, teams, abilities, the catalogue menu and a 45 m shooting range. `PauseMenu` on Escape. |
| `NetworkArena` | Online. Photon Fusion 2, host mode. Movement, shooting, health, abilities, weapon swap and respawn are on the wire; rounds, teams, cover, stances and bots are **not**. |

The online button is dead rather than absent when the networking is off:
`MainMenu` contains no Fusion at all and asks `SceneFlow.CanLoad`.

## The range room

West of `TestArena`'s field, through the opened west wall: a 12 x 54 m hall
with a 45 m lane, marked every 5 m, with a band 1 m up each tall post to read
bullet drop against. The target dummy can be put anywhere on the lane by
**shooting one of the distance plates** on the east wall — not buttons,
because mouse look captures the cursor and a captured cursor cannot press a
uGUI control.

Every weapon number worth knowing is a function of range (damage is full to
25 m and half past 60 m; level aim drops 0.14 m at 10 m against 2.18 m at
40 m), and the only way to read one is to put the target at a known distance.

## Multiplayer (Photon Fusion 2)

Host mode while developing: one player's machine runs the game and plays too,
and Photon's cloud handles matchmaking and relaying, so nobody types an IP
address.

**The SDK is not in this repo.** After cloning:

1. Import the **Fusion 2** SDK `.unitypackage`
   ([SDK & Download](https://doc.photonengine.com/fusion/current/getting-started/sdk-download)).
   Developed against **2.1.4 build 2500**.
2. Import the **Simple KCC** addon
   ([Simple KCC](https://doc.photonengine.com/fusion/v2/addons/simple-kcc)).
   Developed against **2.1.1**, which says it was last tested against Fusion
   2.1.1 — a minor version behind. Nothing has gone wrong because of that; it
   is simply the first thing to suspect if the KCC misbehaves.
3. Create a free **Fusion** app on the
   [Photon dashboard](https://dashboard.photonengine.com/) and paste its App
   ID into the Fusion Hub (**Tools > Fusion > Fusion Hub**).

`FusionDefineToggle` then switches on the `UNITYPB_FUSION` define, which is
what compiles `Assets/_Project/Scripts/Networking` and lets the network arena
build. **The project must compile both with and without it** — four
configurations in all, game and editor assemblies times Fusion and no-Fusion.

### Testing with two peers

Open `NetworkArena`, **File > Build And Run**, press **Quick Play** in the
build, then press Play in the editor and **Quick Play** again with the same
session name. Whoever presses first hosts.

Only the focused window sends input, so shoot from whichever window has
focus and watch both readouts. Tick **Development Build** if you want the
debug HUD in the build.

### Protocol version

`Core/NetVersion.cs` carries `Protocol`, currently **14**. Builds on
different protocols are in different rooms and never meet, which is
deliberate: a silent disagreement about the rules is worse than a refusal to
connect. **Both machines need fresh builds after a bump.**
[docs/network-layers.md](docs/network-layers.md) has every `[Networked]`
property, every `NetInput` field and `NetButton` bit, which callback runs
where, the full protocol history, and the rules for when a bump is required.

## Controls

Read from `Assets/_Project/Input/PlayerControls.inputactions`.

| Action | Keyboard/Mouse | Gamepad |
| --- | --- | --- |
| Move | WASD | Left stick |
| Look | Mouse | Right stick |
| Attack | Left click | Right trigger |
| Crouch | Ctrl | Left trigger |
| Jump | Space | A (south) |
| Ability slots 1–4 | 1, 2, 3, 4 | RB, X (west), Y (north), D-pad up |
| Swap weapon | X | D-pad down |
| Cover markers (hold) | Q | LB |
| Catalogue menu | Tab | View/Select |
| Pause / release cursor | Escape | Start |

Jump reads the **press edge**, not the hold, and `PlayerMovement` gives it a
0.12 s coyote window and a 0.12 s input buffer, because
`CharacterController.isGrounded` flickers off for single frames on ramps.
**Holding jump longer jumps higher** — a third gravity cuts the rise short
when you let go, so the apex runs 0.50 m to 1.29 m. A crouched jump stands up
first in the same press, and is refused outright with no headroom.

The ability keys are bound to a **slot**, never to a particular ability; the
loadout decides what each one is. Slot 1 is Teleport, slot 2 Wired Reflexes,
slots 3 and 4 empty.

**Prone is not a key.** `PlayerStance` has a prone stance with its own hitbox
set, but free movement only toggles stand/crouch — prone is reached by taking
a cover segment whose occupy stance is prone, and `FreeState` stands you back
up to crouched on leaving it.

### Touch, which is genuinely different

`TouchControls` decides once in `Awake` and everything branches off that one
answer, because the pointer means different things on each device. On desktop
mouse look captures the cursor, so there is no pointer left to click a cover
marker with: you hold **Q** and the marker nearest the crosshair is picked.
On touch the markers are always up and are tapped directly, since the finger
is the aim. Stick left, look on the right half, fire bottom right, jump above
it, crouch on the left edge, ability tiles up the right edge.

Both arenas have touch controls. The **Touch tab of the debug menu** hides
them live, which is useful on a phone where the sticks cover a third of the
screen.

## Project structure

```
Assets/_Project/
├── Animation/          # Avatar, controller, 21 named clip slots (generated)
├── Input/
│   └── PlayerControls.inputactions
├── Prefabs/            # Player, Bot, NetPlayer, paintball, splat (generated)
├── Scenes/             # Menu, TestArena, NetworkArena (generated)
├── Settings/           # Weapon, damage, stance, ability assets (generated)
└── Scripts/
    ├── Core/           # EventBus, PaintballPool, SceneFlow, MoveTuning, NetVersion
    ├── Debug/          # Debug menu and HUD panels
    ├── Editor/         # The scene/prefab/asset builders, ClipCheck, hitbox fitter
    ├── Networking/     # Fusion: NetPlayer, NetMarker, NetHealth, NetLauncher (behind UNITYPB_FUSION)
    └── Gameplay/
        ├── Abilities/  # Essence, loadout, Teleport, Wired Reflexes, effects
        ├── Bots/       # Utility-AI bots: vision, hearing, cover, peek, advance
        ├── Catalogue/  # Every weapon, magic, tech and type the game is meant to have
        ├── Character/  # CharacterAnimator, PlaceholderPose, ViewMotion, ViewPerspective
        ├── Combact/    # (sic) Health, DamageSettings, hitboxes, elimination
        ├── Cover/      # Cover segments and markers
        ├── Effects/    # Splats, dissolve, portal
        ├── Match/      # Teams, RoundManager, MatchManager, spawns
        ├── Player/     # Movement, stances, the cover state machine, input, touch
        ├── Team/       # Team assignment
        ├── Testing/    # The range room: dummy, lane, plates, board
        ├── UI/         # Essence meter, ability tiles, round timer, menus
        └── Weapons/    # Marker, Shot, ProjectileSim, WeaponData, spread
```

All scripts are in `Assembly-CSharp` / `Assembly-CSharp-Editor`; there are no
asmdefs.

## Key systems worth knowing about

- **A shot is a trajectory in an array**, not a GameObject and not a
  position. Origin, velocity and fire tick are written once and never again,
  so a shot in mid-air costs nothing to send; position is the closed form
  over those three numbers. Spread is a pure function of the fire tick, so a
  re-simulated tick reproduces the same shot.
- **Every body is a generated jointed mannequin** with a real humanoid
  Avatar, so any humanoid clip (Mixamo, Kinect, store) retargets onto it.
  Offline, 15 hitboxes ride the bones, fitted by role rather than by name.
  All 21 clip slots are currently empty, so bodies are hand-posed by
  `PlaceholderPose`. See
  [docs/characters-and-animation.md](docs/characters-and-animation.md).
- **100-point health, and damage is multiplied twice**: range falloff by the
  weapon, which is the only thing that knows how far the shot flew, and the
  zone multiplier by the body, which is the only thing that knows where it
  landed. Head 2x, torso 1x, legs 0.85, arms 0.75.
- **No buy system, deliberately.** The catalogue menu (Tab) lists all 25
  planned weapons, abilities and character types with a build status each —
  4 of 25 are built — but there is no currency and nothing can be bought.
  Whether there is an economy at all is undecided; don't add one without
  asking.
- **No fall damage, no audio.** `Health.ApplyDamage` is the channel fall
  damage will use, and `PlayerMovement.LastFallDistance` is there to tune
  against, but nothing reads it yet.

## Docs

| | |
| --- | --- |
| [`CLAUDE.md`](CLAUDE.md) | The real working document: every decision, why the code looks like this, known risks, and a dated entry per change. Start here. |
| [`docs/network-layers.md`](docs/network-layers.md) | What is on the wire, where each callback runs, and when to bump the protocol. |
| [`docs/characters-and-animation.md`](docs/characters-and-animation.md) | The mannequin, the hitbox fitter, which clips to fetch and how to import them. |
| [`docs/kinect-mocap.md`](docs/kinect-mocap.md) | Recording your own clips. Written without a Kinect to test against. |
| [`docs/level-power-station.md`](docs/level-power-station.md) | A floor plan for the first real level. Nothing is generated from it yet. |
| [`docs/feature-gap.md`](docs/feature-gap.md) | What Shadowrun did against what this does. **Written 2026-12-06 and not maintained since — several rows are out of date.** |

### Diagnostics

If a scene does not load correctly: **Tools > Diagnose Scene Setup Issues**,
**Tools > Validate Scene References**, or **Tools > Find Missing Scripts In
Scene**. For animation, **Tools > UnityPB > Check Animation Clips** — 21
slots times 4 import settings is 84 tick boxes and every one of them fails
silently.
