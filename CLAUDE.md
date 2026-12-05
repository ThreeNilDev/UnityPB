# CLAUDE.md: UnityPB

Context for Claude Code working in this repo. Unity **6000.3.9f1** (6.3 LTS),
built-in render pipeline, new Input System only (`activeInputHandler: 1`).

## Goal

An original multiplayer team FPS inspired by the *feel* of Shadowrun (2007):
round-based team shooter where guns mix with magic and tech abilities. Four
character types with trade-offs, varied weapons and abilities. It must stay
original: no names, characters, races, art, maps or text from Shadowrun.
Mobile is a possible target, so keep performance and touch input in mind.

## Why the code looks like this

Chris is deliberately reusing classes from two earlier projects, so expect
seams rather than a single coherent architecture:

- a **single-player paintball game vs bots** — the whole of `Gameplay/`,
  `Core/` and `Debug/` comes from here. Health is hit-count based, bots are
  utility-AI, rounds are coroutine-timed. This is why the domain language is
  paintball (`Paintball`, `Marker`, `SplatManager`) in a game that is meant to
  become an FPS with guns and abilities.
- a **puzzle horror game** with PlayStation-era shaders (`PSXShaderKit`). The
  shaders have **not** been brought across yet. If they are wanted for the
  look, that is a separate import; the inherited `.gitignore` from PR 1 still
  referenced `Assets/PSXShaderKit/` and `Assets/FPS Horror Sound Pack/`, which
  is where that reference came from.

Renaming the paintball vocabulary is a real refactor, not a rename: GUIDs,
serialised field names and the `Gameplay/Combact` folder (sic, misspelled)
all hang off it. Leave it unless Chris asks.

## Current state (2026-12-05)

**PR 1 is merged into `main`.** The merge was resolved file by file, because
local `main` and PR 1 had each built the test arena independently and were
complementary, not redundant. See the merge commit for the full reasoning.

What is in place now:

- PR 1's `TestArenaBuilder.cs` (663 lines) replaced main's 336-line version.
  Main's crashed setting the get-only `Hitbox.Zone` property by reflection,
  and behind that had a null `Team` in `CreateSpawnPoint`, unset `[Required]`
  transforms on `CoverSegment`, and no camera or light at all.
- Main's runtime fixes kept: `PaintballPool`, `CoverMarkerDisplay`, `Marker`,
  `PlayerInputReader` (already had PR 1's crouch fix plus null diagnostics),
  `UIInputBootstrap`, `SceneDiagnostics`.
- Real `ProjectSettings/*.asset` committed, not the old hand-written stub.
  `TagManager.asset` holds `Body` at layer 8 and `Hitbox` at layer 9.
- A clean Unity `.gitignore`. The repo previously had none at all.
- `com.unity.ai.navigation` 2.0.10 added; the builder needs `NavMeshSurface`.
- Generated scenes, prefabs and settings assets are **still not committed**.
  Commit them once they look right in the editor.

**Next step: open Unity and run Tools > UnityPB > Rebuild Test Arena**, then
read the first error in the Console. Nothing in the merged state has been run
in the editor yet.

### Not yet done

- **PR 2 (Photon Fusion 2) is unmerged** and was never compiled — it was
  written against the Fusion 2 / Simple KCC docs without the SDK, because the
  download server was blocked. Expect API mismatches. Its branch
  (`claude/project-thread-8ljcrw`) was cut *before* PR 1's prefab fix, so
  merge it onto current `main`, never check it out on its own.
- No networking, no abilities, no buy system in `main`. No fall damage either
  — jump and falling exist, but nothing is hurt by landing.
- `Packages/manifest.json` still lacks `com.unity.test-framework` and the IDE
  packages that PR 1 listed. Add them only if something needs them.

## Layout

- `Gameplay/Player`: CharacterController movement, stances (stand/crouch/prone),
  cover state machine (NavMesh run-to-cover), `PlayerInputReader`, touch look.
- `Gameplay/Weapons`: `Marker`, `Paintball`, `WeaponData`.
- `Gameplay/Combact` (sic): hit-count `Health`, hitboxes, elimination.
- `Gameplay/Match`: Red/Blue teams, `RoundManager`, `MatchManager`, spawns.
- `Gameplay/Bots`: utility-AI bots (vision, hearing, cover, peek, advance).
- `Core`: static `EventBus`, `PaintballPool`, settings.
- `Debug`: debug menu/HUD panels.
- All scripts are in `Assembly-CSharp` / `Assembly-CSharp-Editor`; no asmdefs.

`TestArenaBuilder` is `[InitializeOnLoad]`: it auto-builds once per editor
session if `Assets/_Project/Scenes/TestArena.unity` is missing, and is skipped
in batch mode. `Build()` wraps `BuildCore()` in try/catch so a part-way
failure still reports one readable line.


## Controls, and why they differ by device

The two devices get genuinely different interactions, not one scheme with a
skin, because the pointer means different things on each. `TouchControls` on
the HUD Canvas decides once, in `Awake`, and `PlayerInputReader` reads its
`Active` flag; everything else branches off that one answer.

- **Desktop / pad.** Mouse look captures the cursor, so there is no pointer
  left to click a marker with. Hold **Q** (or pad left shoulder) to bring the
  cover markers up; the one nearest the crosshair is highlighted; click or
  release to run to it. A tap of Q therefore means "take the cover I am
  looking at". Firing is suppressed for the whole hold, because the click that
  confirms is the click that shoots. The on-screen touch controls are switched
  off entirely — not hidden, deactivated, so they cannot eat a click.
- **Touch.** The markers are always up and are tapped directly, since the
  finger is the aim. Stick on the left, look on the right half, fire bottom
  right, jump just above fire, crouch on the left edge at mid height.

Jump is **space** or pad **A**, and the on-screen button on touch. It reads
the press edge, not the hold, and `PlayerMovement` gives it a 0.12 s coyote
window and a 0.12 s input buffer, because `CharacterController.isGrounded`
flickers off for single frames on ramps and at floor joins — without those a
jump on a ramp is silently eaten. A crouched jump stands up first in the same
press, and is refused outright if there is no headroom to stand in. Only
`FreeState` acts on it: jump does nothing while in cover.

`TouchControls` keeps those two things apart deliberately. `IsTouchDevice` is
the input model: resolved in `Awake`, fixed for the session, and what decides
cover picking and the cursor. `Shown` is only visibility, and the **Touch tab
of the debug menu** toggles it live — useful on a phone, where the sticks cover
a third of the screen. Hidden controls are deactivated, not just invisible, so
they are not read either; hiding them does not change how cover is picked. The
component's `Mode` (Auto / Always / Never) overrides the device check.

Canvas child order on the HUD is load-bearing: stick, look area, **cover
markers**, fire, crouch, jump, crosshair. uGUI picks the later sibling, so the
markers must sit above the look surfaces and below the buttons. That is why
`TouchControls` holds a list rather than being a parent object.


## Testing alone (free roam)

Bots are **off by default**. `Tools > UnityPB > Spawn Bots` is a checked menu
item whose state survives a rebuild, and the `Bots` object it produces can also
just be ticked in the Hierarchy, which takes effect on the next Play with no
rebuild. An inactive parent means those `Combatant`s never run `Awake`, so they
never register, and the roster comes back with one team on it.

`RoundManager` then drops into **free roam**: no winner check, no round end, and
an elimination respawns you after `respawnDelay` instead of ending anything.
Turn it off with `freeRoamWhenAlone` on the RoundManager if you ever want the
old behaviour back.

This matters more than it sounds. With one team on the field the winner check
sees an empty enemy team, ends the round at once, and then does it again every
`endDelay` for ever — which is why testing without bots was impossible before.

Free roam reuses `RoundStarted` to respawn, because every listener already
treats that event as "health back, components back on, everyone on their
marks". The round number deliberately does not advance.


## Leaving the world

`OutOfBounds` on the `Game` object watches `Combatant.All` and recovers anyone
below `floorY` (−10). A height, not a volume: nothing outside the arena has
ground under it, so leaving it any way at all becomes falling within a second,
and a box to stay inside would need numbers kept in step with the scene by
hand.

Falling out is an **elimination**, not a free reset, because a round you can
escape from by jumping off the map is not a round. `RoundManager` already
splits the two cases, so free roam respawns and a real round counts a death
with no extra code. The body is moved back *first* and eliminated second, so
the fall stops even if nothing listens to the event. A body already out just
gets moved, with no second event.

Two pieces exist for this and are worth reusing rather than reinventing:

- `Health.Eliminate(cause, zone)` — a death with no shot behind it. `cause`
  may be null, which every handler already reads as "unknown". `TakeHit` now
  goes through it. **Fall damage and environmental kills want this.**
- `PlayerMovement.CancelFall()` — forget the fall in progress: no speed, no
  queued jump, no recorded drop. **Teleport wants this**, or the speed built
  up on the way down carries into the arrival and the distance shows up as a
  fall.
- `Spawner.PlaceOne(combatant)` — one body back on its own mark, counting
  marks the same way `PlaceEveryone` does, so it lands where it would have.


## Test scenes to come (Chris's plan, 2026-12-05)

One room per thing being tested, rather than one arena that half-suits
everything. `TestArenaBuilder` already generates its scene from code, so a
second and third builder are cheap, and a generated scene costs nothing to
throw away and regenerate when the design moves.

- **The cover field** — the current `TestArena`. Movement, stances, cover,
  peeking. Good enough as it is; this is the basic-movement room.
- **A multi-storey building, next to the field — built.** Not a separate
  scene: it is a `Building` child of `Field` in `TestArena`, east of the
  field, reached by walking out through the opened east wall and across an
  apron. Three walkable levels (ground, first floor, open roof) 4 m apart,
  so Teleport's 8 m spans exactly two floors. Two ramps in a stairwell that
  stays open the full height, a window band per floor on the field side, a
  roof with no parapet on that side, and cover on all three levels.
  - Ramps, not stairs: a staircase only bakes as walkable NavMesh if every
    rise stays under the agent's step height after voxelisation, which is a
    gamble; a shallow ramp always bakes.
  - A child of `Field` because that `NavMeshSurface` is
    `CollectObjects.Children`, so one bake covers field, walkway and all
    three levels and run-to-cover works upstairs. A separate surface would
    have needed NavMesh links.
  - Two point lights inside. Nothing bakes lighting and the interior sees no
    sky, so without them it is a black box.
  - The HUD shows an `air` line per body: grounded or airborne, and how far
    the last drop was. Nothing acts on fall distance yet;
    `PlayerMovement.LastFallDistance` is there for fall damage to be tuned
    against.
  - The ground in front of the building is a full-frontage apron, not a
    narrow walkway, because the roof has no parapet on that side: a drop off
    that edge has to land on floor the whole way along.
  - The arena is also walled higher than it needs to be — boundary walls 4 m
    rather than 2 m, the building's three closed sides 11 m, the only
    stand-up cover indoors under a ceiling. That was the stopgap for having
    no kill floor, and `OutOfBounds` has replaced it as the mechanism. The
    heights are belt-and-braces now and could come down if the 3 m roof
    parapet gets in the way of shooting off the back of the building.
- **A weapons and magic room, with a standing dummy.** For damage numbers,
  falloff, per-zone multipliers and ability effects, where a bot that shoots
  back is noise rather than signal. A dummy on the enemy team would take the
  round out of free roam, so it needs either a "dummy" flag that keeps a body
  targetable without counting toward a team, or its own scene with free roam
  forced on.

Hit registration is not a worry: Chris has tested it and it behaves.

## Known risks (check in this order)

1. **Any compile error blocks everything.** If the builder cannot compile, it
   cannot run, so no scene is generated and the Tools menu vanishes. Fix
   compile errors before anything else.
2. **Writing to serialised state from editor code.** Use `SerializedObject` /
   `SerializedProperty`, as the builder's `Set`/`Apply` helpers do. Do not set
   a C# property by reflection: `Hitbox.Zone` is get-only over a `zone` field,
   and that is exactly what broke main's builder.
3. **Stale references after `SaveAsPrefabAsset`.** The references it returns go
   stale once the prefab is imported and serialise as null. Reload from disk,
   as `BuildCore()` does, then let `CheckSceneReferences()` report anything
   still missing.
4. **GUIDs / missing scripts.** PR 1's `.meta` files are now committed, so
   GUIDs are stable across machines. If prefabs show "Missing (Mono Script)",
   something regenerated them; `Editor/SceneValidator.cs` and
   `Editor/SceneDiagnostics.cs` help.
5. **Pink materials** mean a render pipeline mismatch. The project is built-in
   RP; the builder uses `Standard` unless a URP asset is active.
6. **Input**: UI needs `InputSystemUIInputModule`. Old Input Manager calls
   (`Input.GetKey`) throw with `activeInputHandler: 1`.
7. **Fusion, once PR 2 lands.** Verify every API against the imported SDK, not
   from memory: `INetworkRunnerCallbacks` members, `StartGameArgs` fields,
   `SceneRef.FromIndex`, `NetworkButtons.WasPressed`, and Simple KCC's
   `SetGravity` / `AddLookRotation` / `Move` / `GetLookRotation`. Also check
   the `NetPlayer` prefab is in the Fusion prefab table. Escape hatch if the
   Fusion code will not compile: remove the `UNITYPB_FUSION` define in Player
   settings, or move `Assets/Photon` aside, get back to a clean compile, then
   fix the networking errors one at a time.

## House rules

Work in small commits. Explain each fix in plain language. Do not change the
design decisions below without asking Chris.

## Design decisions (from Chris)

- **Netcode: Photon Fusion 2, decided.** Host mode while developing, dedicated
  server later. Internet Quick Play/matchmaking, not LAN-by-IP. Paid tiers OK
  if it grows.
- Netcode rules for ported systems: simulate in `FixedUpdateNetwork` from tick
  input and `[Networked]` state; no `Update`/`Time.deltaTime`/
  `UnityEngine.Random`/coroutine timers in gameplay sim. Hotspots to migrate:
  deltaTime movement, random spread, coroutine round timers, static `EventBus`
  with GameObject refs, NavMesh run-to-cover state.
- **100 HP** with per-weapon damage (replacing hit-count health). Possibly a
  slower pace for mobile.
- **No passive HP regen.** Healing comes from abilities, map pickups/health
  stations, teammates. Draft also has Downed/revive (bleed-out ~20 s, 3 s hold
  to revive).
- **Round-based elimination first.**
- **Magic and tech both need downsides.** Draft: one Energy pool + per-ability
  cooldowns, ability data as ScriptableObjects, 4 slots; e.g. a tech field that
  suppresses magic.
- **4 original races with trade-offs**: frail/high-magic; balanced with more
  money; tanky, low-magic, shield; magic-drain with fast regen. Draft names
  (original): Veilborn, Freeholder, Bulwark, Lodestone.
- **Buy system undecided.** Chris likes a round-buy idea (Perfect Dark Zero
  style) but is wary of balancing guns plus powers. Don't build one without
  asking.
- **Feature gap list: `docs/feature-gap.md`.** What Shadowrun (2007) let players
  do that this game cannot yet, per-system, plus proposed mechanics for the four
  types and a suggested build order. Chris chose Human / Dwarf / Elf / Troll as
  the type names, which supersedes the original draft names below; the four
  archetypes are unchanged and the mapping is in that doc.
- The combat design doc (HP, downed/revive, abilities) is a Claude Doc outside
  the repo: https://claude.ai/artifact/UY7J2KkVDksgBCgwzgRUC1 (draft, not
  final). It is not in the repo.
