# CLAUDE.md: UnityPB

Context for Claude Code working in this repo. Unity **6000.3.9f1** (6.3 LTS),
built-in render pipeline, new Input System only (`activeInputHandler: 1`).

## Goal

An original multiplayer team FPS inspired by the *feel* of Shadowrun (2007):
round-based team shooter where guns mix with magic and tech abilities. Four
character types with trade-offs, varied weapons and abilities. It must stay
original: no names, characters, races, art, maps or text from Shadowrun.
Mobile is a possible target, so keep performance and touch input in mind.

**One standing exception, and only one.** The catalogue menu shows the
source's own ability and weapon names, as development placeholders. Chris
decided this on 2026-12-06 so the menu is readable while nothing has icons.
It is **not** a relaxation of the rule above: every entry carries a
`proposedName` with the original to swap in, the menu's own footer says the
names are placeholders, and they must be replaced before anything ships. See
the catalogue menu section. Do not take this as licence to use source names
anywhere else — not in asset filenames, not in class names, not on the HUD.

## Why the code looks like this

Chris is deliberately reusing classes from two earlier projects, so expect
seams rather than a single coherent architecture:

- a **single-player paintball game vs bots** — the whole of `Gameplay/`,
  `Core/` and `Debug/` comes from here. Bots are utility-AI and rounds are
  coroutine-timed. Health came from here too, as a hit counter, and has since
  been rewritten to 100 points. This is why the domain language is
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

## Current state (2026-12-06)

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
- Generated scenes, prefabs and settings assets are now committed, as of
  2026-12-06: jump and the building were run in the editor and behave.
- The abilities and the damage model were run in the editor on 2026-12-06 and
  behave. Verified against bots: **five torso hits kill, three headshots
  kill.** The headshot count is the one that proves anything about zones —
  torso is 1x, so 20 a hit is exactly what an unwired or null
  `DamageSettings` would also produce, and only the 40 of a head hit is a
  number nothing else in the chain can make. So 100 HP, the marker's 20, the
  head 2x, range falloff, hit registration and elimination by gunfire are
  all confirmed.
- The surge was checked end to end: pressing **2** takes 15 off your health
  at once, the `ON` in the debug `slots` line clears itself about five
  seconds later with nothing pressed, and repeating it until the health is
  gone eliminates you and — in free roam — respawns you. That last part
  matters more than it looks: it is `ApplyDamage` → `Eliminate` →
  `PlayerEliminated` → respawn, the same channel fall damage will use, so the
  channel is exercised and not merely compiled.

**Chris called the health work done on 2026-12-06.** Two gaps are left in it
on purpose, and both are cheap to know about:

- **`HitZone.Arm` is reachable now, and still unread.** The capsule body had
  no arms; the humanoid body has one on each upper arm, forearm and hand.
  **An arm hit is 15**, and that is the number that proves them, the way 40
  proves the head — 20 would be a torso hit and tells you nothing. Chris ran
  the rebuilt arena on 2026-12-13 and the bodies and their hitboxes behave,
  but nobody has read a 15 yet. **The range room is now the place to read
  it**: the dummy stands in a T-pose with its arms clear of its torso, and
  the board names the zone and the number for every shot, so this is one
  trigger pull rather than a hunt.
- **Distance in this arena comes from the diagonal, not from any one axis.**
  Worth writing down because it is easy to measure wrong — the spawns are
  42 m apart, but the ground runs x -15..15 and z -25..25, so corner to
  corner is about 58 m, and standing on the cover on the building's roof puts
  the muzzle around 10 m up. That is how Chris saw falloff: 20 a torso hit
  close up against about 11 at the far corner. It also means the longest
  sightline is a shade under 60 m, so `minimumFraction`'s flat part past
  `falloffRange` is out of reach in here and tuning that number shows nothing.

To check any of this again, read the hp in the debug Players panel after a
single shot rather than counting hits to a kill — one number, one trigger
pull, and nothing to land while a bot runs about.

### Not yet done

- **PR 2 is merged and the Fusion code now compiles. 2026-12-07.** Chris
  imported the SDK — **Fusion 2.1.4 build 2500** and **Simple KCC 2.1.1** —
  set the App ID, and `UNITYPB_FUSION` is live on Standalone, Android and
  Server. So roughly 750 lines written against the docs with no SDK present
  met a compiler for the first time, and produced **one** error:
  `NetLauncher` had `ArraySegment<byte>` where
  `INetworkRunnerCallbacks.OnReliableDataReceived` wants `ReadOnlySpan<byte>`,
  which made our method an extra overload and left the real member
  unimplemented. One parameter type, now fixed and checked against the SDK's
  own source rather than the error text. Both assemblies build clean.
  Simple KCC says it was last tested against Fusion 2.1.1, so it is a minor
  version behind the SDK. Nothing has gone wrong because of that; it is
  simply the first thing to suspect if the KCC misbehaves.
  One warning left alone on purpose: `SimulationMessagePtr` is obsolete
  ("Not used anymore") but is still a member of the interface, so
  `OnUserSimulationMessage` has to keep taking it.
- **Two peers connect, spawn and see each other. 2026-12-07.** The editor
  hosting and a standalone build joining, on one machine, 46 ms apart, both
  on protocol 1. Each spawns a body, each hides its own and draws the
  other's. So the movement spike is proven end to end: the session guard,
  host/client roles, the input packing and the Simple KCC move all behave,
  not just compile. Build it with **Tools > UnityPB > Rebuild Network
  Arena**; the generated scene, prefab and material are committed.
- **What "N in" does and does not mean.** It counts *connected players*, not
  spawned bodies, and that distinction cost an afternoon: the lobby happily
  read `2 in` while `NetworkRunner.Spawn` threw `ArgumentNullException` for
  every player and nothing appeared. The connection half really was working;
  it simply never reached the part where a body exists. **A player count is
  not evidence that anything spawned** — look for a body.
- **A reference assigned mid-build does not survive the save, and this is
  now proved twice.** `NetworkArenaBuilder` assigned the launcher's
  `playerPrefab` from a prefab it had reloaded from disk, the null guard
  never fired once, and the scene still saved `{fileID: 0}`. Reloading
  earlier does not help. The fix is the one `TestArenaBuilder` already
  had — repair *after* the scene has been saved once, when the generated
  prefab is certainly imported, then re-save. Both builders now do it, and
  `NetworkArenaBuilder.RepairPlayerPrefab` logs when it had to.
- **A build starts at scene 0.** `NetworkArena` is index 0 so a build boots
  into the lobby; rebuilding the network arena puts it back in front if it
  gets reordered. The debug HUD is absent from a release build on purpose —
  `DebugHub.OnGUI` is wrapped in `#if UNITY_EDITOR || DEVELOPMENT_BUILD` —
  so tick Development Build if it is wanted. `NetworkArena` has no debug HUD
  in it at all yet, development build or not.
- No buy system in `main`. The ability foundation and Teleport are in; the
  other eleven abilities, the four types and `MetatypeData` are not. Still no
  fall damage — jump and falling exist, and
  `PlayerMovement.LastFallDistance` is there to tune against, but nothing is
  hurt by landing. `Health.ApplyDamage` is now the channel for it, so that is
  a small component rather than a rewrite.
- **Shooting works, over the wire, both directions. 2026-12-07.** The
  long-running "some shots don't register" is found, fixed and played:
  Chris's reading afterwards was `7 fired, 7 struck, 6 hit`, and the one
  miss is the arc rather than the code. `TestArena` is verified too — five
  torso hits still kill.
  Four faults in all, and it is worth knowing which was which, because three
  of them sent us to the netcode and only two belonged there: the
  camera-pivot pitch bug, the accumulated look-delta drift, no crosshair
  against a weapon that drops 0.55 m over 20 m, and finally **`SimpleKCC`'s
  runtime collider sitting on a layer the weapon shoots**, which was not
  netcode at all. See "Over the wire" for that one in full, and known risk 9
  for the rule it leaves behind.
  **What settled it was the counters**, and specifically that the local and
  host numbers *agreed exactly* — "101 fired, 101 struck, 0 hit" on both
  sides clears the wire in one reading and says the fault is geometry. That
  is the thing to do first next time.
  Two suspects reading cleared, worth not re-checking: neither the `Splat`
  prefab nor the `Paintball` prefab has a collider, so paint cannot block
  later shots and shots cannot hit each other's balls.
  Not in `NetworkArena` at all: stances, cover, the state machine, rounds,
  bots, teams. Respawning is, as of protocol 9, and is deliberately not
  rounds. The health bar and the essence meter are in, as
  of 2026-12-13. A proxy sees no splats from shots it did not simulate.
- **TestArena shot a quarter of a metre to the right of the crosshair, and so
  did every bot. 2026-12-30. No protocol bump** -- the networked body was
  already correct and is untouched. Chris, shooting the range dummy: *"the way
  the gun is at the moment doesnt fire near the aim, i noticed that on the
  test dummy, even from a close distance i had to aim quite a bit left of the
  target."*
  - **The `Muzzle` was a child of the `GunArm`**, which sits at x +0.25 for
    the viewmodel to be off to one side, and a shot is spawned with
    `muzzle.position` and **`muzzle.rotation`** -- a rotation the gun arm does
    not change. So every shot flew *parallel* to the view from a quarter of a
    metre to its right, and stayed exactly that far off the crosshair at every
    range. A constant error, which is why closing the distance did not help,
    and why "even from a close distance" is the diagnostic half of the report:
    a convergence or zeroing fault would get better at some range and this one
    never does.
  - **The networked body had this fixed on 2026-12-07 and TestArena never
    caught up.** `NetMarker.muzzleOffset` is `(0, -0.1, 0.45)` and its tooltip
    has explained why the x is zero for three weeks. The offline muzzle now
    hangs off the pivot at the same numbers, so the two bodies shoot from the
    same place relative to the eyes. **This is the cost of the thing having
    two implementations**, and it is the second time the pair has drifted --
    the first was the crouch speed at protocol 10. Neither was caught by
    anything but playing.
  - **It is 42% of a torso and more than half a head.** The torso hitbox is
    0.6 m wide, so a quarter metre is most of the way to its edge, and the
    head is 0.44 m across at its widest. Headshots were close to impossible
    without the leftward lean Chris had learned to apply.
  - **Every bot was doing it too**, which is the part nobody would have
    reported. `Player` and `Bot` come from the same `MakeBodyPrefab`, so the
    bots carried the same offset and fired past their targets on one side at
    every range. It reads as "the bots are bad shots", which is indis-
    tinguishable from a difficulty setting somebody chose on purpose.
  - **What is NOT fixed, and is the real answer:** the ball now leaves the
    middle of the view rather than the barrel of the gun. That is what
    centring buys and the networked body has looked like it for three weeks
    without anyone minding -- at 60 m/s the ball is clear of the frame in a
    frame or two. Putting the ball back on the barrel means **converging the
    shot on what the camera is pointing at** instead of firing parallel from
    an offset, which is a real change: it is also exactly what third person
    needs -- see the crosshair note under the third-person entry, still open --
    and it is simulation, so it is a protocol bump. Worth doing together.
  Both body prefabs are patched by hand as well as by the builder, so this is
  live without a rebuild. **No fresh builds needed**: `NetworkArena` never had
  the bug.
- **The body aims up and down and leans, in code, on top of any clips.
  2027-01-02. No protocol bump** -- presentation. `BodyPosture`, owned by
  `CharacterAnimator`. Chris wants to make his own clip set rather than use a
  stock one, so neither half depends on which clips are in the slots.
  - Bones are found by humanoid role and turned about the **body's** right
    axis in world space, never a bone's local axes, which differ per rig.
  - The bone turn is relative, so it is only right while the Animator rewrites
    the bone first. `Bone.Turn` detects a frame where it did not and starts
    from the earlier pose, or the spine would wind itself round.
  - A melee weapon's arms do not follow the look; only the spine and head do.
  - Offline the hitboxes ride these bones, so a body aiming up or down has its
    upper hitboxes moved with it. Online they are static capsules and do not.
  - **Compile-checked only, not run in the editor yet.** The amounts are
    guesses until Chris has seen them.
- **An embedded texture is not an imported texture, and nothing says so.
  2026-12-31. No protocol bump** -- a material. Chris, after the drift was
  fixed: *"even if the character is all yellow"*.
  - `Human.fbx` carries **six PNGs inside the file**. Unity does not import an
    embedded texture as a sub-asset: the FBX's own material references nothing
    until somebody presses **Extract Textures**, so the character renders as a
    flat untextured tint. There is no warning, no missing-asset marker and no
    magenta -- the one failure mode with no symptom except looking wrong.
  - `ConvertToDissolve` was doing its job correctly the whole time. It copies
    `_MainTex` across, which is the whole reason it is a conversion rather
    than a replacement; there was simply nothing in `_MainTex` to copy.
  - `CharacterBuilder.ExtractCharacterTextures` now pulls them out to
    `Characters/Textures` on the first build that needs it, because it is one
    API call and the alternative was a line in a doc somebody has to read.
    Idempotent by the folder: once they are on disk the FBX remaps to them
    through `externalObjects` and there is nothing left to pull out.
  - **The crouch blend tree cannot be reached, and that is the next thing to
    know.** `CharacterBuilder.CrouchSpeed` is **1 m/s** -- the speed of the
    borrowed sneak clip -- while the body crouch-walks at `Speed 5 x
    CrouchMultiplier 0.6` = **3 m/s**. So the outer ring is hit at a third of
    the crouch speed and the feet slide 3x for the rest of it. This file said
    the crouch tree "is built for" 3 m/s at protocol 10; that was never true.
    Raising the ring to 3 would fix the slide and make the sneak clips cycle
    three times over, so it wants a crouch clip at about 3 m/s rather than a
    different number, and it is a feel decision for Chris either way.
- **The body was walking out of its own collider, because two of the three
  root-transform boxes want baking and the third wants the opposite.
  2026-12-30. No protocol bump** -- import settings; the simulation never saw
  any of it. Chris, in third person for the first time with real clips: *"the
  walk doesnt feel right and i am not sure if its showing the sword animation.
  I think part of it is the animation is moving off centre so its able to move
  through walls as the actual player isnt going through the wall"*. That is
  three separate faults in one sentence and he had the cause of all of them.
  - **Root Transform Position XZ must NOT be baked into pose.** Rotation and
    height are *shapes* of the pose -- a prone body is lying down, a crouched
    one is held low -- and baking is what keeps that shape while the root is
    left alone. Horizontal travel is not a shape, it is **displacement**, and
    displacement belongs to the controller. Baked, the travel stays in the
    bones while the GameObject stands still: the mesh walks away from its own
    collider and snaps back at every loop. Unbaked, it is extracted as root
    motion, and `applyRootMotion` is false on every body here, so it is
    discarded and the clip plays in place -- which is what the blend tree and
    the per-child rates are built on top of.
  - **Both this file and `docs/characters-and-animation.md` said to bake all
    three, and both were written from memory in 2026-12-29, before a single
    clip existed to check it against.** The doc even promised "without this
    the body drifts away from its collider", which is the precise opposite of
    what it does. `ClipCheck` was reporting an *unbaked* XZ as the fault, so
    the one tool whose whole job is to catch this was pointing the wrong way.
    All four are corrected.
  - **It took the katana to make it visible, and that is the general lesson.**
    In first person you cannot see your own body, so a fault in how the body
    is drawn relative to its collider is invisible to the person it is
    happening to. The katana pulls the camera behind the shoulder; the drift
    was there from the first clip and had three weeks to be found.
  - **Second fault: the sword clips had Loop Time off**, so the sword walk
    played once and held its last frame. `ClipImport` built its loop map from
    the base set alone, and Loop Time is a fact about the SLOT -- so a clip
    living only in a variant was never told. It reads every set now, the same
    fix `ClipSpeeds` needed a commit earlier. **Any tool that walks the slots
    has to walk every set**, and that is now three of them.
  - **Third fault, and this one was mine from an hour before: the rebuild ate
    the sword clips.** `MakeController` deletes the controller it is about to
    write, and an override set whose controller has been destroyed reports
    **no overrides at all** -- so reading a variant after that point makes it
    look empty, every slot falls back to the base, and the variant's own clips
    are silently deleted. The base had always been read before the delete,
    three lines up, with a comment saying why. I put the variant's copy of the
    same read in the method where it belonged by subject rather than where it
    had to be by order. Both reads are at the top now, together.
  - **The fix is live without a rebuild**: all 40 clip metas are patched by
    hand as well as by the tool, and the sword clips are back in their slots.
    Run `Fix Animation Import Settings` anyway before adding the next clip --
    it is what sets this on anything new.
- **A weapon brings its own legs, and that needed a second blend tree.
  2026-12-30. No protocol bump** -- clips and an editor asset; the simulation
  reads neither. Chris, after the katana went in: *"i found some with a sword
  animaition which is useful since that is what is showing at the moment"*,
  and then *"generate a sword variant set"*.
  - **`CharacterClips_Sword` is generated FROM the base**, so every slot Chris
    fills in the base fills here too and a sword clip replaces exactly the one
    slot it is for. Which slots are the variant's own is **derived, not
    remembered**: a slot holding the base's clip was copied here and must
    follow the base; a slot holding anything else was put there by hand and
    must survive. No record file and no flag -- the lesson of the borrow
    record, which listed six slots as borrowed, had them filled with real
    downloads, and was one menu click away from deleting all six.
  - **Each set needs a CONTROLLER of its own, and that is the finding.** A
    blend tree child's playback **rate** lives in the `AnimatorController`,
    not in the `AnimatorOverrideController` that wraps it. So two sets over
    one controller play every clip at the same rate whatever clips are in
    them. I had flagged the limitation a level too shallow -- "the speeds file
    is keyed by slot" -- and fixing the file alone would have changed nothing.
  - **The numbers are why it mattered.** `Human@Great Sword Run` travels
    **3.47 m/s** against the 4.40 run ring and `Human@Great Sword Walk`
    **0.96** against the 1.60 walk ring. Sharing the base's rates (1.00x, the
    base clips being almost exactly on their rings) would have left a
    swordsman's legs cycling at **60%** of the ground he covers -- worse than
    the slide the rates exist to remove, and on the one weapon that pulls the
    camera round to look at the body.
  - So: **a controller per set, from the one `MakeController`**, and a
    measurement file per controller, `CharacterClips_Sword.speeds.txt` beside
    `CharacterClips.speeds.txt`. The states, transitions and parameters are
    identical because they come from one method, which is what keeps the
    weapon swap preserving the pose -- `ApplyWeaponClips` replays each layer's
    `fullPathHash`, and those match only because the two trees are built the
    same way. **If `MakeController` ever branches per set, check that first.**
  - **`Measure Clip Speeds` walks every set now.** Loose clips stay in the
    base's file, because a clip in no slot belongs to no set, and one
    measurement per FILE is still the rule -- a clip in both sets is measured
    once.
  - **`Gesture_Magic` is filled at last**, with `Human@Spell Cast`, which
    measures 0.00 in place. That slot has been empty since the project began
    and an in-place gesture is exactly what it wants; nothing about a cast is
    placed by velocity, so it has no filed speed and takes no rate.
  - **Still missing, and it is the same gap as before:** a run-pace strafe
    left and right. Every strafe downloaded so far is at or below 1.88 m/s
    against a 4.40 run ring. The alternative is capping sideways speed to
    about 2 m/s, which is a real change to how the body plays.
  - **Chris has flagged the slow movement himself** -- *"i didnt think about
    the slow movement i wonder if i can find one with a smaller sword"*. Worth
    knowing before anybody reaches for code: a weapon-specific move multiplier
    on `WeaponData` would slow the body to match a heavy weapon's clips rather
    than spinning its legs, and that is **simulation** -- a protocol bump and a
    balance decision, so it is Chris's call and not a tidying job.
  **Both arenas need rebuilding**: `Character_Sword.controller` is a new asset
  and `Katana.asset` now names the set.
- **There is a walk now, and it is the animation set that reopened the
  movement numbers. 2026-12-30. No protocol bump.** Chris: *"add the walk
  speed"*, after the clip work measured why half the blend tree was
  unreachable. This is the entry below being amended, so read them together:
  the reason is neither the map nor an ability, it is a third thing that
  entry did not foresee -- **the clips that exist**.
  - **Half the standing blend tree could not be reached.** The tree has a
    walk ring and a run ring; the body had one speed and 60 m/s^2 of
    acceleration, so it crossed the walk ring in about a twentieth of a
    second. Four of the eight standing clips were never on screen long
    enough to look at, which is why four separate complaints about four
    directions were really complaints about the four RUN clips.
  - **It costs no bit, no field and no protocol bump**, which is the part
    worth knowing before anybody adds a second one of these. The move input
    has always been analogue -- `PlayerMovement.SetMoveInput` clamps the
    magnitude to 1 and never normalises -- so a half-pushed stick has always
    walked, on a pad and under a thumb alike. `NetInput.Move` is a plain
    `Vector2` and a shorter one already meant exactly this. So the walk is
    applied to the stick, on the sender, and arrives as a vector the host
    has understood since protocol 1.
  - **Walking is therefore a KEYBOARD problem and nothing else.** WASD is
    the one device that cannot ask for less than everything. That is what
    keeps this to one line in two files rather than a feature with a button
    on every HUD -- and touch needs nothing at all, because the stick is
    already the lever.
  - **A peer that has never heard of the key reads a walking player
    perfectly**, and simply cannot walk itself. That is the test for whether
    something needs a bump, and this passes it.
  - **0.32, because 5 x 0.32 is 1.60 m/s**, which is the speed the `walking`
    clip itself travels. A walking body plays its walk clip at 1.00x with
    nothing to correct. Deliberately the clip's number and not a round one:
    the clip is the thing that cannot be retuned.
  - Left Shift, or the pad's left stick click. Both were free; the near
    misses are in the controls section.
  **Both arenas need rebuilding** -- the action reference and the multiplier
  are serialised on the reader and the collector, and a prefab keeps its own
  copy of every field.
- **Movement feel is settled for now, and that is a decision rather than a
  stopping point. 2026-12-30.** Chris, after playing the jump: *"That
  actually feels pretty good, i think for now that is good untill the design
  of the map/different skills are used"*. So the run of work from `ViewMotion`
  through acceleration, the gait, the jump arc and variable height is **done
  being tuned**, and the next person to touch these numbers should have a
  reason that comes from the map or from an ability rather than from taste.
  Two things follow from that:
  - **The numbers are not provisional any more.** `MoveTuning` is where they
    all live and every one of them has a written reason; re-tuning one on a
    hunch now costs a protocol bump and two fresh builds for both machines.
  - **What WILL legitimately reopen it**, so it is recognisable when it
    happens: a map with real verticality, which is a question about the jump
    height against whatever the ledges end up being; and the ten unbuilt
    abilities, four of which (Glider, Gust, Shove, Reflex Boost) move a body
    through the air and so are the jump arc wearing other hats. The katana
    swing is the nearest of those, and melee is also the first thing that
    will care how long the landing give lasts.
- **The jump height is yours: let go early and you hop. 2026-12-30. Protocol
  14.** Chris: *"yes add variable jump height, gated for touch"*, which is the
  lever flagged and deliberately left out of protocol 13.
  - **It is a THIRD GRAVITY, not a velocity cut**, and that is the decision
    everything else follows from. The usual way to do this is to multiply the
    remaining upward velocity on the frame the button comes up -- which is an
    instantaneous change, a corner, the exact thing the gait rewrite went out
    of its way to remove everywhere else. More to the point **it is not
    expressible over the wire at all**: Simple KCC keeps its own vertical
    speed and the only ways in are an upward impulse, which cannot subtract,
    and the gravity. So gravity is the one lever both bodies share. The
    consolation prize is the better design: a continuous family of arcs, where
    the longer you hold the higher you go, with no discrete cut point to feel.
  - **The arcs, which is the thing to read.** Take-off is unchanged at 8.5 m/s
    and the rise lasts 0.304 s, so holding past that is the full jump:

    | hold | apex | of full | mounts 1.2 m cover |
    | --- | --- | --- | --- |
    | 0 s (impossible) | 0.50 m | 39% | no |
    | 0.05 s | 0.74 m | 57% | no |
    | 0.10 s | 0.94 m | 73% | **yes** |
    | 0.15 s | 1.09 m | 84% | yes |
    | 0.20 s | 1.20 m | 93% | yes |
    | 0.304 s + | 1.29 m | 100% | yes |

    **The step offset is what makes that table liveable**, and I had to go and
    read it to find out: 0.3 m of free climb means cover is mountable from
    0.9 m, so any hold past a tenth of a second gets you up. Without it the
    threshold would have been 0.25 s -- longer than an ordinary deliberate
    press -- and a normal-feeling jump would have failed to mount cover
    unpredictably, which is the worst kind of bug to ship into a feel change.
    Had I kept believing the 2.5 cm margin I wrote down at protocol 13, the
    honest conclusion would have been that variable height could not coexist
    with mounting cover at this apex at all.
  - **The touch gate is in the INPUT layer, not in the simulation.**
    `TouchHoldButton` gained `minimumHold`, and the jump button is the only
    one that sets it: a tap reports itself held for 0.35 s, which outlasts the
    0.304 s rise, so a phone tap buys the whole arc. Doing it this way rather
    than branching the jump rule on `TouchControls.IsTouchDevice` means there
    is still **exactly one jump rule**, it needs nothing new on the wire
    because `NetInputCollector` reads the same `Held` flag, and a desktop
    player and a phone player who both hold the button get identical arcs.
    The alternative would have put a device test inside the simulation, which
    over the wire is a thing the host cannot verify and would have meant
    sending the device with the input.
    - The tint deliberately follows the finger and not `Held`, or a tap would
      leave the button lit for a third of a second after the thumb had gone.
    - `OnDisable` throws the minimum away where `Release` keeps it: a button
      switched off mid-tap must report nothing, where a finger lifting mid-tap
      is the whole case the minimum exists for.
  - **`JumpCuttable` is the one new `[Networked]` value, and it exists to keep
    the teleport out of this.** A blink hands the body an upward velocity
    through `Launch`, and nobody is holding jump when that lands -- so without
    the flag every upward blink would be cut to a fraction of its height by a
    button the player had no reason to be touching. It cannot be derived from
    the input, because "did THIS rise start with the jump button" is a fact
    about a past tick, and unlike `pendingJump` it has to live for the whole
    rise rather than being spent inside the tick that set it.
  - **It is cleared in `Launch` on both bodies, not where the impulse is
    spent.** The first networked version cleared it inside the
    `pendingJump > 0f` branch, which would have left a purely horizontal
    launch cuttable online and not offline -- a two-adapter divergence of
    exactly the kind the katana entry warns about, in the half of the code
    whose only job is to be the only difference.
  - **The cut cannot bite on the take-off tick**, and that falls out of the
    `jump > 0f` term that protocol 13 put in the rising test for an unrelated
    reason. It is also correct: you cannot have let go of a button you are in
    the act of pressing.
  - **Bots are unaffected**, because bots never jump -- there is no
    `RequestJump` anywhere in `Gameplay/Bots`. A body that nothing tells about
    the button simply never gets a cut, since the flag is only set by a jump.
  **All three body prefabs and TestArena's jump button are patched by hand as
  well as by the builders**, so this is live without a rebuild. **Both
  machines need fresh builds**: a peer on 13 never meets one on 14.
- **The jump has a shape instead of a parabola, and both bodies jump the same
  height. 2026-12-30. Protocol 13.** Chris: *"lets fix the jump arc next"*,
  which had been flagged and left alone twice.
  - **The two bodies were jumping different heights, and now it is measured
    rather than suspected.** `MoveTuning` had a paragraph saying jump was
    deliberately NOT in it, because a `CharacterController` given a vertical
    velocity and a `SimpleKCC` given a jump *impulse* might not mean the same
    thing by the number. That was the right call and the wrong thing to leave
    standing for three weeks. Simple KCC ships as a DLL, and known risk 7 says
    not to write against an API from memory, so it was **disassembled with the
    `ikdasm` that ships inside Unity** (`MonoBleedingEdge/lib/mono/4.5`, run
    through Unity's own `mono.exe` -- the system .NET cannot load it).
    `SimpleKCC.Move` adds `Vector3.up * jumpImpulse` into `KCCData.JumpImpulse`
    and `EnvironmentProcessor.SetDynamicVelocity` applies
    `velocity += JumpImpulse / Rigidbody.mass`. **The mass is 1**, so the
    impulse was a speed all along and the two bodies were simply two jumps:
    **1.225 m offline against 0.900 m online**, 36% apart. Both are 8.5 m/s
    now and `MoveTuning` owns the number.
  - **The Rigidbody mass is load-bearing and invisible**, which is the finding
    worth keeping. It divides the impulse, so setting it to anything but 1
    silently changes the networked jump height and nothing else in the whole
    project -- not the offline jump, not the fall, not the speed.
    `NetPlayer.Spawned` warns if it is not 1, the same way
    `WarnIfAimHasDrifted` exists: a fix for something invisible should leave
    behind a way to see it.
  - **The arc was a symmetric parabola, which is what a thrown rock does.** A
    person drives upward off the ground and is then simply falling, so the
    descent is the faster half -- and a symmetric jump reads as hanging at the
    top however high or quick it is. `riseGravity` is -28 and `fallGravity`
    -48, about 1.7x, which is the usual range; far more reads as being yanked
    down. **That asymmetry is the whole of the fix**; everything else here is
    consequence.
  - **One fall rate for every descent, not one for jumps and one for ledges.**
    Two kinds of falling with two gravities is a rule nobody could learn, and
    stepping off something should feel like coming down from a jump. The
    visible price is that drops land harder -- four metres now arrives at
    **19.6 m/s against 12.6** -- which is mostly the point, since
    `ViewMotion`'s landing dip reads peak fall speed and so got heavier for
    free. It is also the number fall damage will be tuned against when it
    exists, so this is where that came from.
  - **The apex has to clear the cover, which is 1.2 m.** The new arc is
    deliberately a touch HIGHER than the old one, 1.290 m against 1.225 m; it
    is the airtime that came down, 0.700 s to 0.535 s.
    **Corrected 2026-12-30, same day:** this entry first said the old apex
    cleared a 1.2 m bunker "by two and a half centimetres", and that the
    margin was therefore the thing the retune had to protect. Both halves are
    overstated. The `CharacterController` carries `stepOffset` **0.3**, so the
    feet only have to reach about **0.9 m** to step up onto a 1.2 m bunker --
    the real margin was a third of a metre, not 2.5 cm, and clearing the top
    outright was never the binding condition. I asserted the tight figure
    without reading the collider, which is the same mistake as the rotation
    matrix: a number that is one grep away should be grepped. The conclusion
    survives in a weaker form -- the apex should not drop a long way -- and
    it is the step offset, not the apex, that makes the variable jump
    (protocol 14) forgiving enough to be worth having.
  - **`PlaceholderPose.jumpSpeedScale` reads `MoveTuning` now instead of
    carrying a 6.** Its own tooltip already said it "wants to be about the
    jump's own launch speed", so the moment the launch speed moved it was
    wrong by its own rule -- the push-off pose would have saturated through
    the whole rise and the tuck at the apex would have been squeezed. A
    tunable whose correct value is another tunable should read it.
  - **The networked gravity is chosen every tick, not once in `Spawned`.**
    `kcc.SetGravity` writes `KCCData.Gravity` for the current tick, so this is
    derived state and a re-simulated tick picks the same one. The condition
    has to include `jump > 0f` as well as the velocity: `RealVelocity` is
    measured from the LAST move, so on the tick a jump is applied it still
    reads zero or negative, and the take-off tick -- the one tick that decides
    the height -- would get the fall rate.
  - **Offline the branch is on the velocity, not on `airborne`.** The apex is
    the moment the arc changes and `airborne` is true either side of it. At
    exactly zero it takes the fall rate, which is the apex itself and is where
    the heavier of the two should start.
  - **`TestArenaBuilder` wrote nothing to `PlayerMovement` at all**, relying on
    the field initialisers, which works only because that prefab is rebuilt
    from nothing every time -- `AddComponent` in edit mode does run them. It
    writes all seven explicitly now, like `NetworkArenaBuilder` always has.
    The day the prefab stops being regenerated is the day the crouch-speed bug
    happens again.
  - **It made yesterday's blink regression smaller for free.** The 9 m/s
    upward exit now climbs 1.45 m rather than 2.02 m under the heavier rise
    gravity, so a pure-vertical blink overshoots its floor by that much less.
    The forward jump-blink covers 9.4 m rather than 11.4 m and is airborne
    0.74 s rather than 1.13 s -- less distance, but it was never the distance
    that was wrong.
  **All three body prefabs are patched by hand as well as by the builders**, so
  this is live without a rebuild. **Both machines need fresh builds**: a peer
  on 12 never meets one on 13.
- **A blink is aimed, and you come out of it moving. 2026-12-29. Protocol
  12.** Chris, after the gait landed: *"when you jump and teleport I dont
  think you are exiting at the same velocity as it feels like there are
  levels its trying to reach rather than a skill ... it just doesnt feel like
  when jumping forward it gives you a boost in the direction youre going
  whilst up and just a set height above like just Y = +10 as i think that is
  the weirdness to the jump"*. Two separate causes, and he had put his
  finger on both of them in one sentence.
  - **`Direction` returned a bare `Vector3.up` whenever you were airborne**,
    whatever you were pressing. So a running jump-blink went straight up
    eight metres and nowhere else — literally his `Y = +10`. It is up
    *blended* with the way you are pressing now, so full forward is 45° and
    the stick is analogue in between.
  - **And `MoveTo` cleared every velocity the body had**, so you arrived
    dead-stopped at the top and dropped. Up, stop, fall: three discrete
    states with nothing to aim, which is the whole of "levels its trying to
    reach rather than a skill". The arrival is handed a velocity along the
    blink's own direction now.
  - **The weight is `MoveInput`, not `MoveDirection`, and that distinction is
    the correctness of the whole thing.** `MoveDirection` is NEVER zero — it
    falls back to the way the body is facing, deliberately, so a directional
    cast while standing still goes forward rather than nowhere. Blending it
    straight in sends an *unpressed* jump-blink off at 45°, rising 5.66 m
    instead of 8 and drifting as far sideways, which is the upper floor going
    out of reach again — the same complaint `maxDrop` was raised to 500 for.
    Weighted by the raw stick instead, **press nothing and the blend is still
    exactly `Vector3.up`**, so the two-floor traversal case is untouched.
    Hold nothing to climb, push forward to cover ground.
  - **The numbers, since none of this is visible from the code.** A plain
    jump peaks 1.23 m and lasts 0.7 s. A full-forward jump-blink now peaks
    6.67 m, stays up 1.13 s after the cast and covers about **11.4 m** of
    ground, against **nothing at all** before. The one regression is the
    no-input case: 9 m/s of lift on top of the eight metres takes the apex to
    10.03 m, so a pure-vertical blink now sails about 2 m past the floor it
    was aimed at and drops back onto it. That stays inside the building's 4 m
    storey, and `exitSpeed` 0 restores the old arrival exactly.
    **Every one of those numbers changed the next day at protocol 13**, when
    gravity stopped being symmetric: the plain jump is 1.29 m over 0.535 s,
    the forward blink peaks 6.38 m, stays up 0.74 s and covers 9.4 m, and the
    pure-vertical overshoot fell to 1.45 m. The argument is unchanged and the
    regression got smaller on its own.
  - **The downward clamp is in the ability, not in the adapter, and that is
    the one structural decision here.** A crouched blink goes down, and a
    downward exit would fire you at the floor at 9 m/s. The networked body
    *cannot* express that anyway — the KCC keeps its own vertical speed and
    the only way in is the impulse argument of `kcc.Move`, which is
    meaningless negative. So clamping over there alone would have been a real
    difference between the two bodies, diving on one and not the other,
    hidden in exactly the half of the code whose whole job is to be the only
    difference. `TeleportAbility.ExitVelocity` is the one rule both read;
    `NetPlayer.Launch` still guards its argument as belt and braces.
  - **`pendingJump` is a plain field, not `[Networked]`**, because the
    loadout is simulated *above* `kcc.Move` in `NetPlayer`'s own tick — which
    is why that call is there rather than the loadout having a
    `FixedUpdateNetwork`. It is written and spent inside one tick and never
    survives to the next, and a re-run writes the same value from the same
    input, which is the test derived state has to pass. An ability's kick
    **replaces** the jump button's rather than adding to it: both are "how
    fast upward does this tick start", and summing them is a two-button trick
    nobody designed and nobody could aim.
  - **`Launch` deliberately leaves `airborne` false**, where my first version
    set it true. `TrackFall` only re-reads `peakY` on the first airborne
    frame, so setting it here would have left the peak at wherever you were
    *before* the blink and reported the height it lifted you as a fall.
    Leaving it to `CancelFall` means the arc is measured from the arrival.
    Nothing acts on `LastFallDistance` yet, so this would have been a quiet
    wrong number waiting for fall damage to read it.
  - **Nothing new goes over the wire** — no bit, no field, no `[Networked]`
    property — and it bumps anyway. It is the fourth reason in
    `NetVersion`'s list, and Teleport's distance is the example given for it:
    movement is predicted, so two peers disagreeing about where a blink puts
    you is a rubber-band on every cast rather than an error anybody can read.
  - **A grounded blink gets the boost too and you will barely feel it**,
    which is worth knowing before it reads as a bug. Ground friction is
    50 m/s² against the air's 12, so 9 m/s decays to walking pace in about
    0.08 s on the floor and persists for most of a second in the air. The
    ability is simply more expressive airborne, which is where it was asked
    to be.
  `Teleport.asset` has both new keys written by hand as well as by the
  builder, so this does not wait on a rebuild. **Both machines need fresh
  builds**: a peer on 11 never meets one on 12.
- **The body walks instead of marching, and is capsules instead of crates.
  2026-12-29. No protocol bump** — a pose and a mesh, neither of which the
  simulation reads. Chris, before testing the katana: *"i think the issue
  with the character is that is doesnt really move like a human ... the arm
  movement to me and the way it jumps feels like it should be for a robot
  rather than a human"*.
  - **All 21 clip slots are empty**, which is the finding that framed the
    rest. Every body in both scenes is hand-posed by `PlaceholderPose`, and
    the clip pipeline has been finished and waiting since 2026-12-29 — it
    needs Mixamo files, which need an Adobe login, which is why it is
    Chris's download and not something to work around. **He chose to have
    the placeholder rewritten first anyway, knowing the first clip deletes
    all of it**, because clips are all-or-nothing.
  - **A sine is the shape of a pendulum, not of a walk**, and that is the
    whole of why the old version read as a machine. A pendulum spends equal
    time at every part of its swing, so both legs did the same thing at the
    same rate for ever. A real stride is **two different motions**: the foot
    is planted for about 60% of the cycle, during which the thigh rotates
    slowly and EVENLY as the body passes over it, and in the air for the
    other 40%, during which it whips through in less time. `stanceFraction`
    is that split and `Leg()` is the two halves. Everything else here is
    detail on top of it.
  - **Four things each said "machine" on their own**, and they are worth
    knowing as a checklist for the next procedural thing:
    - *The arms did not move at all*, locked in a gun hold at every speed.
      Even carrying a weapon the shoulders counter-rotate against the hips.
      A body walking with dead arms is the clearest tell there is.
    - *The trunk did not move at all.* Hips and chest counter-rotate each
      step, the body rises **twice** a cycle (once per leg) and sways
      **once** (weight crossing from foot to foot) — two rhythms on one
      clock, which is what stops it reading as a single wobble.
    - *The knee used `Max(0, cos)`, which has a corner in it.* A corner in
      an angle is a visible snap at any amplitude, and reducing the swing
      cannot hide it. Nothing in here has a corner now; `Smooth` and half
      sines over whole phases are why.
    - *The feet were not driven.* Flat feet on rotating legs skate. The
      ankle now undoes the thigh and the knee as well as rolling heel to
      toe, which is the difference between walking and sliding. This is why
      the component gained two bone references and `CharacterBuilder` had to
      change.
  - **The jump was ONE pose held for the whole flight**, which is a
    mannequin being carried through an arc. It is three shapes now — push
    off, tuck at the apex, reach for the floor — all read from one number,
    the vertical speed over `jumpSpeedScale`. Plus `airSplit`: the stride's
    phase freezes on takeoff, so whichever leg was forward stays forward,
    because two legs in exactly the same place is a doll.
  - **Landing is an edge on `airW` falling, not a grounded test.** Reading
    "grounded this frame" would fire on every ramp seam — the flicker
    `airW` exists to smooth, and the same flicker jump's coyote window
    exists for.
  - **Stopping eases out rather than cutting.** The old version had
    `if (speed < 0.1f) swing = 0`, so coming to a halt snapped the legs
    straight. A threshold on a continuous value is a corner wearing a
    disguise.
  - **The trunk was three cubes and the joints were nothing.** Limbs and
    head were already capsules and a sphere, so that was the blocky half
    Chris meant. Capsules now, and balls at the shoulders, elbows, hips and
    knees — a capsule's domed ends already meet cleanly at a STRAIGHT joint,
    and it is the bent one that leaves a notch on the outside of the elbow.
    Eight more renderers a body, 20 to 28, which is worth knowing with
    mobile on the list.
  - **The hitboxes cannot be affected by any of this**: they are fitted from
    the bone *positions* before a single mesh is hung on, and the limb
    widths are unchanged.
  **Both arenas need rebuilding**, for the feet, the joint balls and the
  capsule trunk.
- **There is a katana, and a weapon to swap it with. 2026-12-29. Protocol
  11**, in two commits: `TestArena` first and the wire second. Chris: *"I think we should create the Katana next as I want
  to test the motion"*, and *"it can be a test of a 2nd weapon as we havent
  tested how to swap"*. Both halves of that are the point: it is the first
  second weapon this project has had, and it is the only thing that puts the
  camera behind the shoulder now.
  - **It does not swing and does not hurt anybody, on purpose.** Chris chose
    that scope when asked: he wants it to walk around with, not to fight
    with. Melee damage is new combat code on both bodies, a networked swing
    and balance numbers nobody has decided, and doing it now would have
    delayed the motion test the katana exists for. `WeaponData.kind` is the
    seam it slots into.
  - **The weapon decides what the camera does, not the body.**
    `WeaponData.thirdPerson` is a flag on the asset and `ViewPerspective`
    asks `WeaponSlots.WantsThirdPerson` every frame. So a second melee weapon
    costs an asset and no code — the same bargain `AbilityLook` strikes for
    what a cast looks like, and the reason neither component grows a switch.
  - **The Melee reason is a state, re-requested every frame.** Like the
    airborne one and unlike the blink: putting the katana away brings the
    camera in because the hold runs out, so there is nothing to switch off
    and nothing that can get stuck on. `meleeHold` is 0.12 s, which is only
    there so the state can be asked rather than remembered.
  - **`WeaponSlots` has two ways in and that is not duplication.** `Swap` is
    a request from a player; `Select` is a statement of fact from whoever
    owns the decision. Offline that is the same component. Over the wire the
    index is `[Networked]` and only `NetPlayer` may call `Select` — one
    method for both would let a client's keypress change what it thought it
    was holding until the next tick corrected it, which is the rubber-band
    the acceleration work went out of its way to avoid. `Select` is also
    silent when nothing changes, because over the wire it is called every
    tick and raising `Changed` on each would rebuild the HUD text fifty
    times a second.
  - **The katana is on the BODY's right hand, not on the gun arm**, and that
    is the one piece of this that is not obvious. Holding it pulls the camera
    back, and `ViewPerspective` switches off every renderer in the
    first-person view on its way out — so a katana built as a viewmodel would
    be hidden at exactly the moment you are meant to be looking at it. On the
    bone it is posed by whatever is animating the arm and everybody sees it.
    The gun arm's own `WeaponViews` only has the gun cube to put away.
  - **A third component that hides by deactivating rather than by disabling
    renderers.** `ViewPerspective` owns `enabled` across the first-person
    view; `ViewCastHand` and now `WeaponViews` both deactivate instead, so
    the two mechanisms never meet. Three is a rule rather than a coincidence:
    **anything hanging off the gun arm hides by `SetActive`.**
  - **`WeaponViews` goes on the hand, never on the model it hides**, for the
    reason the casting hand's dissolve found the hard way: a component on the
    object it deactivates cannot switch it back on.
  - **Swap is X, pad d-pad down, or the HUD tile.** Chris picked the tile
    over a key alone — *"i wonder if we should do the same as shadowrun as it
    looks like a button in their UI"* — and on a phone it is the only way
    there is, since there is no X key and the ability keys already own 1–4.
    Q was taken by cover and pad north by an ability, which is worth knowing
    before adding the next binding.
  - **The tile is bottom-CENTRE, not bottom-right**, against the source and
    against `hud-reference.md` element 9. That corner is the one place on a
    phone that is completely spoken for: fire owns the bottom 252 px, jump
    272–402, and four ability tiles above that. Same clash that moved
    essence, the round clock and the health bar, and the same answer.
  - **`WeaponKind` is append-only**, like every other enum here — known
    risk 8. `Projectile` is 0 so that `Marker.asset`, written before this
    existed, reads back as what it was.
  - **Over the wire it is one new bit and one new `[Networked]` int.**
    `NetButton.SwapWeapon` at 7, appended as the rule requires, and
    `NetPlayer.HeldWeapon`. The int is the interesting half: it cannot be
    derived from the input, because it is the running total of every swap
    ever pressed, and **an accumulated value is not a shared value** — the
    rule the aim bug left behind, and this is the same shape. One dropped or
    repeated press and the host thinks you have a gun while you think you
    have a sword, permanently, with nothing on either machine to say so. And
    the host is the one that decides whether your trigger works, so the host
    would be right and you would simply be unable to shoot.
  - **It is simulation, not presentation, which is what puts it on the wire
    at all.** A katana does not fire, so which weapon is out changes what a
    tick does. That is the test the protocol rules ask for, and it is the
    reason this bumped where the hand and the flash did not.
  - **The mirror runs in both `FixedUpdateNetwork` and `Render`, and both
    are needed.** A proxy never runs the tick at all, so the tick's copy
    reaches the host and the input authority and nobody else — everyone
    else would watch a stranger swap and go on seeing a gun. The same split
    `NetHealth` already lives with. The tick's copy is kept as well because
    `NetMarker`'s trigger gate reads it, and that has to be *this* tick's
    answer on a client re-running a past one; `Render` is a frame behind and
    is the wrong number to simulate from.
  - **Only the state authority advances it.** A client re-running a past
    tick would swap again on every re-simulation — the same reason the
    ability loadout is simulated on the host alone.
  **Needs both arenas rebuilt**, `Katana.asset` is new, and **both machines
  need fresh builds**: a peer on 10 never meets one on 11.
- **A blink stays in first person and throws a hand, and the hand dissolves.
  2026-12-29. No protocol bump** — presentation. Chris, after going back to
  the original: *"Also it only looks like that with the sword, when first
  person it does a hand animation"*, and then, asked which way to take it,
  **match the original**.
  - **`ViewPerspective.onBlink` is off.** The camera now only pulls back when
    you are airborne, and later for the sword when melee exists — which is
    Shadowrun's actual rule. Everything under it still works and is still
    tuned; switching the one flag back on restores the third-person blink
    exactly as it was, which is why none of it was deleted.
  - **`ViewCastHand` is the replacement**, and it is new: the off hand comes
    across the view, splays, and goes, in a third of a second. Built from
    primitives like the mannequin — a palm, four fingers on knuckle
    transforms so they bend about their base, and a thumb that does not bend
    because an open hand is what the splay has to read as.
  - **It hides by deactivating, never by disabling renderers.** That is not
    style. `ViewPerspective` owns `enabled` on every renderer in the
    first-person view — that is how the gun arm vanishes when the camera
    pulls back — and two components writing the same flag would leave a hand
    hanging in mid-air in third person. Deactivating the root composes with
    it instead, and the two mechanisms never meet.
  - **The camera reference is what keeps it off everybody else.** Over the
    wire the hand is on the prefab, so it is on every body in the session.
    `NetPlayer` leaves the camera disabled on a body that is not yours, which
    is the same test `ViewPerspective` uses; without it a proxy throws a hand
    out of its own forehead on every cast it mirrors.
  - **Magic only, not tech.** A spell is the thing you do with your hands;
    Wired Reflexes is a wire in your spine and already says so with the view
    opening up and the edges going dark. One comparison to change if that is
    too fine a distinction in play.
  - **The cost, and how Chris got rid of it the same day.** Switching the
    blink to first person meant you no longer saw your *own* dissolve, because
    in first person your own body is shadows-only — it was something only
    other players ever saw on you. Chris: *"can we not see the hand disolve
    when he holds it up?"* So the hand carries it. Better than what it
    replaced: at arm's length the burning edge and the sparkles are legible,
    where a whole body across the room is mostly silhouette.
  - **Five beats, and Chris wrote the order:** *"starting the teleport should
    show the hand, after you see the palm of the hand it should disolve then
    teleport, you could see the hand going back to normal for the reverse
    disolve"*. So: raise, show, fade, return, lower. The hand is **still**
    while it burns — a hand that moved through the effect reads as two things
    happening rather than one thing happening to it.
  - **One beat in that list is a lie, and it is worth knowing which.** The
    teleport does not happen between the fade and the return. It has already
    happened, on the tick the press landed, before the gesture started.
    Putting it where Chris describes means the cast *waiting* for the
    gesture — a cast time — which is a rule change in the simulation, new
    networked state and a protocol bump, not something presentation can do on
    its own. The `gone` beat exists and is where a cast time would slot in,
    which is why it is a named field with its own duration rather than zero.
  - **The dissolve writing is `DissolveWriter` now**, a plain class rather
    than a component, shared by `BodyDissolve` and `ViewCastHand`. The second
    `BodyDissolve` on the camera pivot is gone with it, and so is the
    awkwardness that made it sit there — a MonoBehaviour on the hand would be
    deactivated with the hand at exactly the moment it was asked to start.
    The split that is left is the clean one: one way of writing `_Dissolve`
    and `_Origin`, two curves. A body only ever dissolves **in**, because a
    teleport moves it between two ticks and there is no interval to dissolve
    away in; the hand has an interval, because the hand is not where the body
    is going.
  - **The thumb is on −x, and that is the only part that says which hand it
    is.** Held palm-toward-you with the fingers up, a right hand has its thumb
    on your left. It was on +x and read as a left hand — the kind of thing
    nobody can name but everybody sees. Chris: *"i think its its the right
    hand then it should be a bit further right as it felt a bit central"*, so
    it moved to +0.17 in the pivot's space too.
  - **Palm toward you, not fingers forward.** Chris: *"it should be showing
    you the palm of the hand not pointing forward"*. The hand's own axes are
    palm-normal along Y and fingers along Z, so a quarter turn back about X is
    what turns a hand lying flat into one held up facing you — `castRotation`
    is −82° there.
  - **Three things wrong with the first hand, 2026-12-29.** Chris: *"The hand
    isnt rotating, plus its so dark it doesnt really look like a hand but its
    good i can see the disolve and it is better than what it was like, here is
    a reference how the hand movement, it starts from both hands on the
    pistol"*.
    - **It was rotating. There was nothing to see.** `raise` was 0.08 s, which
      at sixty frames is four, and a quarter turn in four frames is a cut
      rather than a movement — the hand was at its cast rotation by the second
      frame. 0.17 s now. Worth remembering as a shape: "it isn't animating" is
      often "it animated between two frames".
    - **One near-black material is a silhouette, not a hand.** It is a
      fingerless glove with bare fingers in the reference, and that contrast
      is most of what says "hand" at this size. Two materials now — `Hand.mat`
      for the glove, a good deal lighter than it was, and `HandSkin.mat` for
      the digits — with the glove covering the first third of each finger,
      which is where a fingerless glove ends. Both on the dissolve shader, so
      both burn together.
    - **It rests on the weapon now**, which is Chris's reference: the gesture
      is a hand leaving a grip and coming back to it, not a hand appearing
      from nowhere. The side effect is worth as much as the gesture — the
      first-person view is a hand holding a gun rather than a grey cube
      floating on its own. `restOnWeapon` was off on the networked body, which
      had no weapon viewmodel at all to rest on; it has one now, and the
      entry below is why.
  - **Every number in the dissolve is in metres, and a hand is not a body.**
    A separate `Hand.mat`, because at the body's `_NoiseScale` of 6 one noise
    cell is about 17 cm — a whole hand sits inside one and simply pops — and
    `_SweepTop` of 1.8 m is a person's height, which across 10 cm of palm is
    no sweep at all. So 55, and the sweep set to the hand's own span. This is
    the thing to remember before putting the dissolve on anything else small.
  - **It is the LEFT hand, and it was the right one for a day.** Chris,
    2026-12-29: *"in the test arena the hands holding the gun is correct
    however the hand raise isnt, i think its because its the right hand which
    is raising, when it should be the left. The right hand is on the gun"*.
    He is right, and the mistake is instructive: on its own a hand of either
    chirality looks fine, and it only became wrong the moment it rested on
    the grip, because the gun arm is the right arm — so both hands were on
    one arm. The day before, the fix had gone the other way: *"i think its
    its the right hand then it should be a bit further right"*, which moved
    the thumb to −x and the pose to the right of centre. Both of those are
    now mirrored back.
    - **`rightHand` is one bool and touches the thumb and nothing else.**
      That is not a shortcut, it is the finding: on a hand built from eight
      cubes the thumb is the only asymmetric part, so chirality is the sign
      of its x and of the yaw that splays it. The pose mirrors with it, and
      a mirror about the pivot's YZ plane negates the yaw and the roll and
      leaves the pitch alone — so `castRotation` went (−82, 12, 8) to
      (−82, −12, −8) and `restRotation` (6, −58, −28) to (6, 58, 28), with
      no new numbers invented.
    - **The rest position did not move**, and that is the part worth not
      getting wrong on the next pass. A support hand goes to the weapon
      whichever hand it is, so it stays at x +0.21 on the grip; it is only
      the raised pose that crosses to the other side of the view.
  - **The networked body has a gun in front of it now, and never had one.**
    Chris: *"In the network, then gun isnt showing"*. It was absent on
    purpose and the purpose had expired: the muzzle over the wire is
    computed from the body's position and the networked aim rather than read
    off a transform, so nothing in the simulation ever needed a gun arm, and
    the hand was the only viewmodel that body had. Then the gesture became a
    hand leaving a grip, and a hand gripping thin air is worse than no hand.
    Same placeholder cube, same place on the pivot, no `Muzzle` child and no
    `GunArmPlacement` — there is no `CharacterController` here to read a
    crouch off. It shoots nothing; it is there to be looked at and to be the
    thing the hand lets go of.
  - **The wrist needs a roll, not a bigger pitch, and that is arithmetic
    rather than taste.** Chris, after the rebuild: *"it looks like he is
    doing a roman salute"*, and after the fix for it, *"the hand motion is
    upside down"*. Both are the same fact. The fingers are local +z and the
    palm is local −y, and under an X rotation **both ride the same sine** —
    y′ = −sin θ for the fingers, z′ = −sin θ for the palm — so a pitch that
    puts the fingers up necessarily turns the palm away, and one that shows
    the palm puts the fingers on the floor. No value of one angle does both.
    The second half is a **180° roll about the hand's own axis**, which is
    exactly what a forearm does to show somebody a palm: supination.
    `castRotation` is (−82, 12, 188).
    - **Check a sign against `Quaternion.Euler(90,0,0)`, which pitches a nose
      DOWN.** I asserted the opposite from memory, wrote it into a tooltip as
      if derived, and shipped a hand that hung upside down. One known value
      settles it in a line; intuition about Unity's handedness does not.
    - The four axes are worth re-checking numerically after any change here,
      because none of them is visible from the Euler triple: fingers → +0.99
      y, palm → −0.93 z, thumb → −0.94 x, forearm → −0.99 y.
  - **It has an arm now, and that was the real complaint.** Chris, with an
    in-game shot of the original beside ours: *"there is no way that could be
    connected to a body ... what i would like is the third screenshot which
    shows the arm comes up from the body"*. A hand alone in the middle of the
    screen is a floating prop whichever way round it is, and three passes
    spent on the wrist were never going to touch that. A glove cuff and a
    bare forearm run 0.25 m back from the wrist along −z, which held up is
    straight down — past the bottom edge of the frame at this distance
    (0.19 m of half-height at 70°, 0.20 at 75°), so it leaves the view rather
    than stopping in mid-air where you can see it stop.
  - **The fingers fan, and the fan lives in the knuckles.** Four parallel
    sticks read as a comb however far apart they are. The spread is a yaw
    about the palm's normal, built into each knuckle — and `Place` had to
    start *composing* its curl onto the built rotation instead of assigning a
    bare Euler, which threw the fan away on the first frame. They also stop
    at 9° rather than 0: dead straight fingers are a garden fork.
  - **The flag is named for an axis now, `thumbOnPositiveX`.** It was
    `rightHand`, and it got flipped twice in one day, because which hand a
    thumb at +x *looks* like depends on how the wrist is turned — which is a
    different file. An axis is a fact about the builder; a hand is not.
  - **The thumb is on the viewer's left, which is strictly a right hand, and
    Chris has ruled on it.** Held palm-out with the fingers up, thumb-left is
    a right hand and thumb-right is a left one. He drew the gesture twice
    with the thumb on the left, and when I said so: *"this is correct but the
    hand must not show enough details to know that or the thumb/movement of
    the hand doesnt resigter as showing the palm"*. That is the right call
    and it generalises: **at eight cubes and half a second, legibility beats
    anatomy**, and the thumb's job here is to say "open palm", not to say
    which arm it is on. It is still the off hand in every other respect — it
    comes up on the left of the view and leaves the grip while the right
    stays on it.
  - **The thumb comes out of the palm plane now**, 28° toward the palm side.
    Chris: it should be *"raised towards the camera"*. A thumb lying flat in
    the plane of the fingers is most of why a splayed hand read as a paddle;
    a real one sits on the palm side and swings forward of it, and that is
    where an open hand's depth comes from.
  - **And that needed `ViewPerspective` to stop leaving quietly.** It bails
    out early on a body whose camera is disabled, which is every proxy, so the
    first-person renderers kept whatever the prefab was saved with — fine
    while the only one was a hand that `ViewCastHand` deactivates itself,
    and a gun cube sticking out of every stranger's head the moment there
    was a second. It hides them on the way out now: one pass, then a bool
    test a frame, `HideGunArm` being guarded by its own flag. **The general
    shape: an early-out that leaves presentation in its serialised state is
    a bug waiting for the second thing to be added to that state.**
  **Needs rebuilding** after all of this, and this is the fifth time in one
  day: the hand has grown a forearm, the fingers fan, and the thumb has
  moved. **Every one of the five passes was a different fault** — too fast to
  see, too dark to read, the wrong arm, back-to-front, upside down, and not
  attached to anything. Not one was visible from the code. Two things to take
  from that: get a screenshot in front of a viewmodel on the first pass
  rather than the fourth, and when the note says a hand "doesn't look right",
  suspect what is *missing* from the frame before re-deriving the angles of
  what is in it. The arm was the complaint all along.
- **A body arrives in a flash now, and leaves embers. 2026-12-29. No protocol
  bump** — all of it presentation. Chris, after going back to the original:
  *"it looks like they include some bright light after it appears, maybe we
  can add a glow to the disolve, i also noticed there are these
  artifacts/particles after the light"*.
  - **The glow had to be a real light, not a brighter shader.** The dissolve
    shader already carries a glowing edge, twinkling sparkles and a rim
    shimmer, all of it ported from price-ceiling, and all of it written in
    HDR — `_EdgeColor` is `(0.5, 1.2, 4)`. This project has **no bloom pass**,
    so every one of those channels clamps at white and the glow goes nowhere.
    That is worth remembering before reaching for an HDR colour again: in
    built-in with no post stack, above 1 is the same as 1. So the arrival
    throws a `Light` — point, no shadows, `ForcePixel`, a fifth of a second —
    which lands on the floor and the walls, and *that* is what reads as a
    flash in the reference shots.
  - **The lever the shader does still have is width.** 0.12 of the body
    burning for 0.3 s is not enough to see, so `_EdgeWidth` is 0.22 and
    `_Sparkle` is 1. Written explicitly by both builders' `MakeBodyMaterial`,
    and patched into the four body materials by hand, because a material keeps
    its own serialised copy of every value — the crouch-speed trap again.
  - **The embers are a `ParticleSystem`, built and tuned in code.** This file's
    own header used to end "this is not the change that should introduce a
    particle pipeline". It was right about that change and wrong about this
    one. The rule it was protecting is intact: still no authored effect
    assets, still everything built in code.
  - **Looping with emission off, bursting through `Emit`.** The one arrangement
    where a second teleport does not wipe the embers of the first: replaying a
    one-shot system clears what is still in the air. Culling forced to
    `AlwaysSimulate`, since a system fed by `Emit` is not predictable and Unity
    would warn and do this anyway.
  - **A third generated material, `AbilitySpark.mat`, additive.** Alpha-blended
    light over a dark floor is a grey square. It is an asset rather than a
    runtime `Shader.Find` for the usual reason — a legacy particle shader
    nothing references is stripped from a build exactly like a project one.
    `AbilityEffects` falls back to the line material when it is missing, so
    the embers are there before a rebuild, just duller.
  - **The flash fires on arrival, not on the cast.** It hangs off the same
    guard the streak does: on a body this machine is not simulating the
    arrival is interpolated over a frame or two, so a flash fired on the cast
    counter alone goes off at the departure end.
  **Needs a rebuild** for `AbilitySpark.mat` and the `sparkMaterial`
  reference. Everything else is live.
- **The teleport stopped refusing places you can obviously stand, and third
  person got out of the way. 2026-12-29. No protocol bump** — the refusal runs
  on the host alone and nothing new is on the wire, so a peer on an older
  build behaves identically; both still need the same build for protocol 10.
  Chris, after playing: *"maybe it spends too long in third person, it kinda
  seems fine if youre jumping but when you are just going forward it seems too
  long ... i think it should go to third person pretty instant ... One bug is
  that the teleport stops working even if youve got enough magic"*.
  - **A direction with nowhere to land no longer eats the press.** This is the
    bug. `Direction` picks *one* way to go from the stance — up while
    airborne, down while crouched — and if every distance along it failed the
    floor check the cast did nothing at all. Two cases, both easy to hit and
    neither looking like anything from the inside: holding crouch on the
    ground floor, where there is nothing under the ground floor; and two
    blinks upward, which put you higher than the floor ray could reach. The
    stance direction is still tried first and still wins wherever it works —
    that rule is untouched — but `Activate` now hands over to the movement
    direction instead of returning false. Strictly additive: it only ever
    turns a dead press into a working one.
  - **`maxDrop` 16 m → 500 m.** It was never meant to be a survivable-fall
    test and sixteen metres made it one by accident; what it is for is "the
    void outside the map", where there is nothing below for any distance at
    all. Also written into `Teleport.asset` by hand, which was missing the key
    entirely, so the fix does not wait on a rebuild.
  - **`probeShrink` never actually shrank the probe.** Shrinking the radius
    moved the end spheres apart to fill the same height, so the bottom of the
    probe capsule sat exactly on the floor the body was standing on — the one
    thing the tooltip promised it would clear. The freed slack now lifts the
    bottom, and only the bottom: dropping the top as well would let the probe
    fit under a ceiling the body does not, and arriving inside one is worse
    than being refused. Same three lines in both adapters.
  - **The HUD invented a bug of its own.** `lastRefusal` was only written to
    `DebugHud` when it was non-empty, so the line stayed on screen for ever
    and still read "nowhere to go" long after the next cast had gone through.
    It writes `ready` now. Worth remembering as a shape: a status line that is
    only written on failure is a status line that lies.
  - **Third person: `blinkHold` 1 s → 0.4 s, `blinkSnap` 0.65 → 1.** The hold
    is the "too long" Chris named; the snap is the "pretty instant", and it is
    also why he could not see the dissolve. At 0.65 the camera was still on
    its way out while the 0.3 s dissolve ran, so the dissolve played against
    the inside of his own head and what was left to watch was the body
    standing there afterwards. Both are defaults on components the builders
    create fresh, so **a rebuild is what picks them up**.
- **The dissolve is on the bodies, and the teleport reads better. 2026-12-29.
  No protocol bump** — all three are presentation. Chris, after playing the
  port: *"yes switch the bodies over to the dissolve. I can see the portal but
  the timing doesnt quite seem right (i think it needs to go to third person
  quicker) and also i think it would be better if the portal was 2d and you're
  jumping into it rather than being around it"*.
  - **The bodies dissolve in on arrival, not out on departure**, and that is
    not a shortcut. A teleport moves the body between two ticks: by the time
    anything knows a cast happened the body is already at the far end, so
    there is no interval to dissolve it away in. Faking one means holding the
    body back, which is a gameplay change made for a visual effect. The
    arrival is also the better half — a body assembling itself out of nothing
    is what sells having been somewhere else.
  - **The shader works in body space, not object space, and that was a real
    bug avoided.** price-ceiling's items are one mesh each, so object space is
    fine there. A mannequin here is forty-odd primitives parented to bones,
    each with its own tiny object space — in object space every limb would
    have dissolved identically and simultaneously, a row of little independent
    dissolves rather than one body going. World space alone anchors the
    pattern to the map, so a walking body swims through it and the
    bottom-to-top sweep becomes an absolute altitude. So the shader takes
    world position minus `_Origin`, and `BodyDissolve` writes `_Origin` every
    frame — which is the whole reason that component exists rather than the
    shader doing it alone.
  - `MakeBodyMaterial` reassigns the shader on **every** build, unlike
    `MakeMaterial`, which returns early on a material that already exists.
    `Mannequin.mat` and the rest have been Standard since the first build, so
    a load-and-return would have left them there and the dissolve would have
    silently never happened. Same shape of mistake as a prefab keeping its own
    serialised copy of a field, which is how `crouchSpeedMultiplier` survived.
  - **Third person now snaps out 65% of the way instantly**, then eases the
    rest, and `pullOut` is 0.16 → 0.07. Smoothing alone could not be quick
    enough: a blink has no run-up, so nothing knows a cast happened until the
    body is already at the far end, and a smooth pull-out arrives after the
    0.35 s streak has finished. Jumping outright would be worse than late, so
    it takes most of the distance at once and eases the last — which reads as
    the camera being knocked back by the teleport rather than as a cut.
  - **The spirals are offset along the travel** by `portalStandoff`, instead
    of being centred on the body. That is the whole difference between a door
    and an aura: the departure one now sits ahead of where you left, so it is
    the thing you jumped into, and the arrival one sits behind where you
    landed — which is exactly where the third-person camera is looking from,
    so you see yourself come out of it. The two changes feed each other, which
    is why Chris noticed both at once.
- **The price-ceiling dissolve and portal, ported to built-in. 2026-12-29. No
  protocol bump** — effects. Chris pointed at his other project,
  `ThreeNilDev/price-ceiling`: *"using the disolve i created in another game
  would be good. I also wonder if we could use the glowing spiral i used as
  the portal you are running into to teleport"*.
  - **They could not be copied.** price-ceiling is **URP**; UnityPB is
    built-in. Both shaders `#include` URP's ShaderLibrary and tag their pass
    `UniversalForward`, so a straight copy would not have compiled at all.
  - **Ported, not rewritten.** Every bit of the effect is arithmetic and came
    across unchanged — `Hash31`, `ValueNoise`, `DissolveValue`,
    `ApplyDissolve`, the glowing edge, the sparkles, the rim shimmer; and
    `Swirl`, the five-layer parallax tunnel, the pulsing edge band. Only the
    plumbing was rewritten: `GetVertexPositionInputs` → `UnityObjectToClipPos`,
    URP's Forward+ cluster light loop → the main directional light plus
    `ShadeSH9`, `ComputeFogFactor`/`MixFog` → the `UNITY_*_FOG` macros, and
    the portal's tangent basis built by hand.
  - **The PS1 controls are all still there and all default to off.** The one
    deliberate change of intent: in price-ceiling the vertex jitter, affine
    warp and colour banding *are* the look, and in UnityPB a wobbling,
    swimming character would read as a fault. Turn `_Affine` and `_Dither` up
    and `_ColorSteps` down to get it back.
  - **The spiral is wired in and safe.** `AbilityEffects` hangs two discs on
    a blink — the door you left by and the one you came out of, both facing
    along the travel, the departure one fading faster so the eye is handed
    from one to the other. Additive and transparent, unlike the opaque box it
    is in price-ceiling, because it is in mid-air for a second and has to fade
    rather than pop. Alpha goes through a `MaterialPropertyBlock`: every body
    shares the one material, so writing to the material would fade two
    players' teleports together, and `renderer.material` would leak a clone
    per body per cast.
  - The dissolve was held back for Chris to decide on, since using it means
    the bodies render with it instead of Standard. He said yes the same day —
    see the entry above, which is where the body-space fix and `BodyDissolve`
    live. `EffectAssets` has no `DissolveMaterial`: a body needs a material per team
    colour rather than one shared one, so each builder's `MakeBodyMaterial`
    makes them — and those are what keep the shader referenced by the build.
  - Materials are generated assets, per known risk 11: nothing else
    references `UnityPB/Portal`, so without a material on disk pointing at it
    the build strips the shader and it draws magenta on the phone while
    working perfectly in the editor. That is the hit-zone bug exactly.
  - **No bloom, so no actual glow.** The HDR colours above 1 bloom in
    price-ceiling because it has a post-processing volume. UnityPB has no
    post-processing at all, so this will be *bright*, not glowing. Adding
    bloom costs fill rate on a phone, which is the platform that matters here,
    so it is a whole-project decision and is not taken in these files.
  - **Unverified, and the one thing I could not check:** shaders do not
    compile outside Unity, so unlike all the C# in this repo these two have
    **not** been compile-checked. Any error shows in the console on first
    import. If `UnityPB/Portal` is missing, `EffectAssets` says so with a
    pointer to that — a shader that fails to compile is simply not found.
- **Bodies have mass. 2026-12-29. Protocol 10.** Chris: *"yes do both as
  protocol 10"* — acceleration, and the crouch speed that disagreed.
  - **Acceleration.** Both bodies computed `velocity = direction × speed`:
    full speed on frame one, dead stop on release, no mass at any point. They
    now travel toward that target at a fixed rate. Three rates, because they
    are three different feels: `groundAcceleration` 60 (about a twelfth of a
    second to full pace), `groundFriction` 50 (stopping takes marginally
    longer than starting), `airAcceleration` 12 — far lower, which is what
    makes a jump commit to its arc instead of being steered like a hovering
    camera.
  - **`MoveTowards`, never `Lerp`.** An exponential approach to a target
    depends on how the time was chopped up, so two machines at different rates
    would accelerate differently and a re-simulated tick would not reproduce
    itself. A fixed rate × delta is exact.
  - **`PlanarVelocity` is `[Networked]`, and that is not optional.**
    Acceleration makes the move depend on how fast the body already was, so it
    is simulation state a re-run must start from. As a plain field, a client
    correcting a late tick would accelerate from today's speed toward a past
    target and land where the host never put it — a rubber-band that never
    heals. Deriving it from the KCC's `RealVelocity` to save 12 bytes was
    tempting; `NetMarker`'s header is the argument against, since the aim bug
    it records was exactly that trade taken and regretted.
  - Both arrival paths clear it — `PlayerMovement.CancelFall`,
    `NetPlayer.Teleport`, `NetAbilityBody.MoveTo` — or a respawn after falling
    out of the world arrives still carrying the speed you ran off the edge
    with. It also costs a teleport its run-up, which is arguably the point: a
    blink that kept your momentum would be a free sprint through a wall.
  - **`Core/MoveTuning.cs` is the fix for the class of bug, not just the bug.**
    The crouch speed differed because the number lived in two files that never
    mention each other. All five now come from one place that both components
    default from and both builders write. The builders *must* write them: a
    prefab keeps its own serialised copy of every field, so changing a C#
    default does nothing to a prefab that already exists — which is exactly
    how 0.5 survived being "fixed" in code.
  - **Flagged, not changed:** `jumpSpeed` 7 offline vs `jumpImpulse` 6 online.
    The same shape of discrepancy, but a `CharacterController` given a vertical
    velocity and a `SimpleKCC` given a jump impulse do not mean the same thing
    by the number, so whether they produce different heights is **unverified**.
    Measuring it is its own job; folding them into `MoveTuning` on the
    assumption they are one number would be worse than leaving them apart.
  **Both scenes need rebuilding, and both machines need fresh builds.**
- **Clips are the next animation step, not Kinect. 2026-12-29. No protocol
  bump** — editor tooling and a doc. Chris chose this over acceleration when
  asked, on the strength of one finding: **the clip pipeline is already
  finished and waiting.** `CharacterClips.overrideController` has 21 named
  slots, blend trees already driven by the parameters `CharacterAnimator`
  writes, and `HasRealClips` switches `PlaceholderPose` off the moment **one**
  slot is filled. Free Mixamo clips retarget onto it today — the Avatar is
  humanoid — with no code at all. Kinect is a later, better capture source for
  the Gesture layer, not the way in.
  - `ClipCheck` — **Tools > UnityPB > Check Animation Clips**. 21 slots × 4
    import settings is 84 tick boxes and every one fails *silently*: a wrong
    rig does not retarget, a BAKED root XZ walks the mesh off its collider
    entirely, and neither prints anything. (That sentence said "an unbaked
    root" and had the fault exactly backwards until 2026-12-30 -- see the
    root-transform entry.) It lists every
    slot, what is in it, and what is wrong — reading only, because the fix is
    a tick box and a human deciding which clip belongs where.
  - The **stance summary** is the part to read. Clips are all or nothing: one
    clip anywhere switches the placeholder off for the whole body, and every
    unfilled slot then plays Unity's default humanoid pose, a half-crouch with
    the arms out — which offline the hitboxes take too. So the question is
    never "how many clips" but "which stances are safe to test".
  - **Found while checking the blend positions against the code, and fixed at
    protocol 10:** `StanceSettings` crouches at ×0.6 of 5 m/s = 3 m/s, which is
    what the crouch blend tree is built for, but
    `NetPlayer.crouchSpeedMultiplier` was **0.5**, so a networked body
    crouch-walked at 2.5 m/s into a tree topping out at 3 — foot sliding,
    online only, crouched only, invisible until there were crouch clips to
    slide. See the protocol 10 entry.
- **The view reacts to the body moving. 2026-12-29. No protocol bump** — it is
  a camera. Chris: *"improving how the players move as it does feel a bit AI /
  generic in its current state, i dont know what we can do before we move to
  kinect mo cap"*. `ViewMotion` is the first answer, and the cheapest, because
  it is **not animation at all**: step bob, a dip on landing, a little roll
  into a strafe. In first person you cannot see the body, so no amount of
  motion capture on it would have fixed this — a camera travelling on a
  perfectly level line at a constant height is the loudest "this is a camera,
  not a person" signal a game can send.
  - **Driven by distance travelled, not by a clock.** That is the difference
    between bob that reads as footsteps and bob that reads as seasickness:
    walking into a wall at full input and zero speed does not bob, and
    stopping stops it mid-step.
  - Two head dips per stride, one sway, with the dips landing where
    `PlaceholderPose` has a leg at full swing — so the camera dips as a foot
    plants rather than against it. Both read `strideLength`; the two numbers
    have to match.
  - The landing dip uses the **peak** fall speed while airborne, not the speed
    on arrival. Reading it on arrival fails twice over: `PlayerMovement` has
    already clamped to −2, and over the wire `RealVelocity` changes once a
    tick, so at a high frame rate several frames report the same post-landing
    zero and the dip never fires.
  - It has no callback of its own; `ViewPerspective` calls `Tick` and composes
    the result, because both want the same frame's velocity and both write the
    same transform. The bob is converted out of the **body's** space into the
    pivot's, because the pivot is pitched — added raw, the vertical bob would
    become a forward-and-back lurch as soon as you looked down.
  - Known rough edge, left alone deliberately: a respawn after falling out of
    the world arrives carrying the peak fall speed, so it dips on arrival.
    `maxDip` bounds it to 0.14 m over 0.28 s, which reads as the body settling
    rather than as a fault.
  - **The bigger half, acceleration, landed separately at protocol 10.** See
    that entry: `ViewMotion` is what the view does about the body moving, and
    protocol 10 is the body actually having mass to move.
  **Both scenes need rebuilding.**
- **Third person, the way Shadowrun does it. 2026-12-29. No protocol bump**
  — where the camera sits is one machine's business; see the worked example in
  `docs/network-layers.md`. Chris: *"lets do the third person camera next,
  following shadow runs idea of it only being with certain items"*.
  **Half superseded the same day**: the blink stopped pulling the camera back
  and became `ViewCastHand` instead, once Chris went back to the original and
  found the third-person view is the katana. The entry below is still accurate
  about the machinery, which is untouched and still drives the airborne
  reason; only `onBlink` changed, and it changed to false.
  - Checked first, because Chris had it slightly differently: Shadowrun (2007)
    is a **first-person** shooter that drops to third person for particular
    things — the katana, and while smoke is up. So the idea is right and it is
    not a toggle: the camera moves *because of what you are doing*.
  - `ViewPerspective` is that. A reason asks for the camera with
    `Request(reason, hold)`; when every reason has let go it comes back. Two
    reasons are detected rather than pushed in — `Airborne` off
    `ICharacterBody`, `Blink` off the loadout's cast counter and the
    `AbilityLook` on the asset, the same signal `AbilityEffects` draws from.
    `Melee` is a third slot with nothing calling it yet, which is what a
    katana will use. Each has a flag so it can be switched off without code.
  - **One component, both bodies**, which is the whole point: it needed
    nothing on the wire, because everything it reads already arrives
    everywhere.
  - Two structural changes it needed. `TestArena`'s camera was *on* the pivot;
    it is now a `View Camera` child of it, matching how `NetworkArena` has
    always built it, so the camera can slide back without fighting
    `PlayerLook` over the pivot. And your own body now rests **shadows-only**
    on both bodies rather than being switched off over the wire — otherwise
    third person looks at an empty patch of floor. A side benefit worth
    having: online you now cast your own shadow, which you never did.
  - It never calls `SetActive`. Whether a body is in play belongs to one owner
    — `EliminationHandler` offline, `NetPlayer` over the wire — and a camera
    that activated the body would undress a corpse: be eliminated while
    airborne and the mesh of a body that is out comes back with the camera.
  - `[DefaultExecutionOrder(100)]`, the only execution order in the project,
    because it sphere-casts from the pivot and the pivot is written in
    `LateUpdate` by somebody else. Losing that coin toss does not look like a
    race; it looks like the camera snagging on walls while you turn.
  - Aiming is untouched and was checked both ways: offline a shot leaves the
    `Muzzle` transform under the pivot, online `NetMarker` builds the muzzle
    from the body's position and the networked aim. Neither reads the camera.
    What *does* change is that the centre-screen crosshair stops agreeing with
    where the shot lands while the camera is out — which is why `distance` is
    2.6 m and not 5. **Not yet solved**; it would need the aim converging on
    what the camera is pointing at.
  **Both scenes need rebuilding.**
- **Bodies come back, and teleport stops dropping you out of the world.
  2026-12-29. Protocol 9.** Three things Chris reported after playing:
  - *"when a player is out they are unable to move or shot but nothing happens
    in the game and the player has to leave to rejoin"* — protocol 7 stopped a
    dead body acting and nothing had ever been written to start it again.
    `NetRespawn` waits `respawnDelay` and puts the body back on a spawn point,
    whole. **It is not rounds** — no teams, no roster, no score — and its
    header says so; `Revive` is the seam rounds will take over. The HUD draws
    `OUT — back in 3` off the one new `[Networked]` value, the tick you
    return on, so being out is a rule with a clock rather than a frozen body.
  - *"you can fall of the screen quite easy with it"* — `TeleportAbility` goes
    through walls on purpose, and the arena is a walled box standing in
    nothing, so eight metres through the perimeter put you in the void.
    It now requires something to land on below it (`maxDrop`, 500 m: the test
    is "is there a map down there at all", not "is this a survivable drop" --
    it was 16 m until 2026-12-29, and that broke the upward blink) and tries
    the shorter hops first, so teleporting at a wall stops you short of it.
    `NetRespawn` also carries `OutOfBounds`'s job for this scene, as a
    backstop for falling out any other way.
  - *"make the shoot button bigger on mobile as its a bit awkward to hit"* —
    150 → 220, with jump and the ability tiles moved up to clear it. The
    numbers were duplicated in `TestArenaBuilder` and `NetTouchHud`; they are
    `TouchLayout` now, one copy, which is also what a control-layout editor
    would write to if that parked idea ever happens.
  **Both scenes need rebuilding.**
- **The hit zones are off by default, with a toggle in the menus. 2026-12-29.
  No protocol bump** — a view option, and two machines set differently must
  still agree about the game, which they do: the zones are drawn or not and
  the hitboxes are untouched either way. They were on in `NetworkArena` from
  when that scene was nothing but a shooting test; once the bodies became
  humanoids, the other player was an opaque stack of red, gold and blue
  capsules. `DebugOptions.ShowHitZones` holds it, persisted in `PlayerPrefs`
  so a phone build does not forget it on every launch, and it raises
  `Changed` so `HitboxView` redraws where it stands rather than needing a
  restart. The toggle is in all three menus — the front screen, `PauseMenu`
  and the networked lobby's running panel — because the one that matters is
  whichever is in front of you while you are looking at a body. The range
  room's dummy sets `alwaysOn` and ignores the option: its zones are the
  point of the room. **Both scenes need rebuilding** for the dummy's flag.
- **Abilities are visible now. 2026-12-29. Protocol 8.** Chris: the teleport
  "feels like its a bug rather than feature, same with the other one". Both
  were drawn with nothing at all. `AbilityEffects` gives the blink a streak
  and two rings, and the surge a trail, a FOV punch and a vignette; the whole
  of it is in "What a cast looks like". The bump is for two new `[Networked]`
  values — a cast counter and the slot it came from — because a one-shot
  ability leaves no trace in the running mask, so a client was told nothing
  about a teleport at all. **That also fixes a gap nobody had noticed:**
  `CharacterAnimator`'s cast gesture has existed since 2026-12-06 and had
  never once played on a client, including for your own body, because a
  client does not simulate its own casts either. **Both scenes need
  rebuilding** — TestArena also writes `AbilityLook` onto the two ability
  assets, which NetworkArena then loads.
- **One build plays both. 2026-12-29. No protocol bump** — menus are a single
  machine's business. A new `Menu.unity` boots the build and offers PLAY
  OFFLINE, PLAY ONLINE and QUIT; `TestArena` gains a `PauseMenu` and so an
  exit of any kind for the first time; `NetworkArena`'s LEAVE returns here.
  The whole of it is in "The three scenes, and getting between them".
  **Needs `Tools > UnityPB > Rebuild Menu` and a TestArena rebuild.**
- **Networked bodies are humanoids, not capsules. 2026-12-29. No protocol
  bump** — animation is presentation, the wire format and the simulation are
  both untouched. Chris asked for it after testing: "the players are capsules
  and not humans". `NetworkArena`'s prefab now gets the same generated
  mannequin, the same `Avatar` and the same override controller as
  `TestArena`, driven by the same `CharacterAnimator`. Three pieces made that
  possible:
  - **`ICharacterBody`** (`Gameplay/Character/`), so the animator stops
    holding serialised references to four components a networked body does not
    have. See the Characters and animation section.
  - **`CharacterBuilder.MakeMannequin(..., fitHitboxes: false)`**, so the net
    body gets the meshes without the 15 bone hitboxes. It keeps the three
    static capsules. Why that matters is in the same section — short version,
    `PlaceholderPose` is `Time.deltaTime`-driven and so poses differently on
    every machine.
  - **`CharacterBuilder.LoadAvatar()` / `LoadClips()`**, because
    `NetworkArenaBuilder` must *load* those two assets and never call
    `MakeAvatar`, which deletes and recreates at the same path and so hands
    out a new GUID, breaking every existing reference. A clone that has never
    built `TestArena` has neither, so it warns and falls back to the capsule.
  `feetY` is `0` on this body against `TestArena`'s `-1.08`: the KCC's origin
  is already the feet. **`NetworkArena` needs rebuilding for it.**
- **An `OUT` body now stops acting. 2026-12-29. Protocol 7.** Chris found it
  in testing:
  the HUD said `OUT` and the player could still move, shoot and eliminate
  other people. Nothing was wrong with the damage — `NetHealth` mirrored the
  number correctly — the gap was that **`NetworkArena` has no match layer at
  all**, so nothing ever consumed the result. `TestArena` has
  `EliminationHandler` listening for `PlayerEliminated`; the `NetPlayer`
  prefab has no `EliminationHandler`, no `Combatant` and no `Team`, so there
  is no roster, no teams (`TeamId.None` is hostile to everyone, which is why
  anybody could eliminate anybody) and nothing to switch a dead body off.
  The gate: `NetHealth.IsOut` exposes the **`[Networked]`** flag, not
  `Health.IsEliminated`, because it is read inside `FixedUpdateNetwork`,
  where a client re-running an old tick must get that tick's answer — Health
  is mirrored in `Render` and is never rolled back. `NetPlayer` blanks the
  tick's `Move` and `Buttons` rather than returning early, so gravity still
  settles the body, ability timers still count down and the speed and jump
  scales still reset — a surge running at the moment of death ends instead of
  freezing at full strength. Look is left working on purpose. `NetMarker`
  gates **only** the trigger: `StepShots` keeps stepping, because a shot
  already in the air belongs to the world, and deleting it mid-flight would
  let a player save a team-mate by dying.
  This is a gate, not rounds. Nothing respawns an `OUT` body in
  `NetworkArena` yet, so it stays frozen — see the parked and pending work.
- **Abilities run in `NetworkArena`. 2026-12-13.** Essence, the loadout,
  Teleport and Wired Reflexes, with the essence meter and the four tiles on
  screen and the tiles tappable on touch. Protocol 6. The whole of it,
  including why only the host simulates and what a client has to do anyway,
  is in "Abilities over the wire" in the Abilities section. **Both scenes
  need rebuilding for it** — `TestArena` because the loadout's component
  references moved onto a new `PlayerAbilityBody`, `NetworkArena` for
  everything above.
- `Packages/manifest.json` still lacks `com.unity.test-framework` and the IDE
  packages that PR 1 listed. Add them only if something needs them.

## Layout

- `Gameplay/Player`: CharacterController movement, stances (stand/crouch/prone),
  cover state machine (NavMesh run-to-cover), `PlayerInputReader`, touch look.
- `Gameplay/Weapons`: `Marker` (the shots it has in the air, as trajectories),
  `Shot`, `ProjectileSim` (the pure core), `ShotViews` (the balls),
  `WeaponSpread` (deterministic spread), `WeaponData`, and `Paintball` —
  which is now only the visible ball. See the shooting section.
- `Gameplay/Combact` (sic): `Health` (100 points), `DamageSettings` (per-zone
  multipliers), hitboxes, elimination, and `HitboxView` — the debug draw of
  the zones, which is how the hitbox-versus-silhouette gap became visible.
- `Gameplay/Character`: `CharacterAnimator` (feeds the Animator from
  movement, stance, look and casts; presentation only) and `PlaceholderPose`
  (hand-poses the mannequin while no clips are assigned).
- `Gameplay/Abilities`: `Essence` pool, `AbilityData` (ScriptableObject),
  `AbilityLoadout` (slots + the tick loop), `TeleportAbility`,
  `WiredReflexesAbility`, and `IAbilityBody` — the seam between an ability
  and the kind of body it is on, with `PlayerAbilityBody` and
  `NetAbilityBody` as the two adapters. `AbilityEffects` and `AbilityLook`
  are the presentation half, and read-only: see "What a cast looks like".
- `Gameplay/Match`: Red/Blue teams, `RoundManager`, `MatchManager`, spawns.
- `Gameplay/Bots`: utility-AI bots (vision, hearing, cover, peek, advance).
- `Gameplay/Catalogue`: `GameCatalogue` (the asset) and `CatalogueEntry`:
  every weapon, magic, tech and type the game is meant to have, built or not.
- `Gameplay/Testing`: the range room's furniture — `TargetDummy` (the body
  that records what hit it), `ShootingRange` (the lane, and where on it the
  target stands), `RangePlate` (a plate you shoot to work the range) and
  `RangeBoard` (the two readouts). Test instruments, not gameplay: they read
  `Time.deltaTime` and are not meant to survive a port to Fusion.
- `Gameplay/UI`: `EssenceMeter`, `AbilitySlotTile`, `RoundTimer`, `BuyMenu`,
  `ClickRelay`, `MainMenu` (the front screen) and `PauseMenu` (TestArena's
  way out). Touch controls live in `Gameplay/Player` instead, with the
  reader that consumes them.
- `Core`: static `EventBus`, `PaintballPool`, settings, `SceneFlow` (the only
  place that knows the three scene names) and `NetVersion` — the protocol
  version, which lives here rather than with the networking so that it exists
  before the networking does.
- `Debug`: debug menu/HUD panels.
- All scripts are in `Assembly-CSharp` / `Assembly-CSharp-Editor`; no asmdefs.

`TestArenaBuilder` is `[InitializeOnLoad]`: it auto-builds once per editor
session if `Assets/_Project/Scenes/TestArena.unity` is missing, and is skipped
in batch mode. `Build()` wraps `BuildCore()` in try/catch so a part-way
failure still reports one readable line.


## The three scenes, and getting between them

Added 2026-12-29, because one build could be played offline *or* online and
never both: a build boots at index 0 and stayed there, with no way to reach
the other scene and — in `TestArena` — no way out of the process at all.

- **`Menu.unity` is index 0** and `MainMenu` is the whole of it. `MenuBuilder`
  owns that position: it is the one place that puts a scene at the front, and
  both arena builders call `MenuBuilder.AddSceneToBuild()` after adding
  themselves. `NetworkArenaBuilder` used to force *itself* to index 0 on every
  rebuild; it now claims the front only among the arenas and hands it on.
- **`SceneFlow` is the only place that knows the scene names**, and it moves
  between them by **name, never by build index**. An index is a position in a
  list three builders write to. Fusion is the one exception and has to stay
  one: `NetLauncher` hands it `SceneRef.FromIndex` of the *active* scene, read
  at runtime, so it survives any reordering.
- **Every load is guarded** by `Application.CanStreamedLevelBeLoaded`. A scene
  missing from Build Settings otherwise throws mid-frame with the old scene
  already half gone; asking first turns it into one line naming the scene.
- **The online button is dead rather than absent** when the networking is off.
  `MainMenu` has no Fusion in it at all — it compiles in the no-Fusion
  configuration — and asks `SceneFlow.CanLoad` instead, which is false exactly
  when `UNITYPB_FUSION` is off, because `NetworkArenaBuilder` is itself behind
  that define and so never builds or registers the scene.
- **Both ways back share one bargain**, the one `BuyMenu` already struck:
  opening the menu switches `PlayerInputReader` off, and *its* `OnDisable` is
  what hands the cursor back and zeroes the move and fire intents. On desktop
  the cursor is captured while you play, so a menu you cannot point at is a
  menu you cannot use.
  - `TestArena`: `PauseMenu` — Escape or Start, or a `MENU` chip top-right on
    touch only (`GEAR` has top-left). Resume / Main Menu / Quit.
  - `NetworkArena`: `NetLobbyUI`'s `LEAVE` now calls `NetLauncher.LeaveToMenu`,
    which shuts the runner down and loads the menu **from `OnShutdown`**, not
    beside it — Fusion's scene manager owns the loaded scene and must not have
    it pulled out mid-teardown. An *unexpected* shutdown deliberately stays
    put, because the status line is the only place the reason is written;
    there is a `MAIN MENU` button in the idle lobby for that case.
- **Nothing pauses, despite the name.** Over the wire it cannot — the
  simulation is the host's — and one scene behaving differently from the other
  would be worse than neither. Bots and the round clock keep running behind
  `PauseMenu`.

## Characters and animation

Full guide: `docs/characters-and-animation.md`; recording your own clips:
`docs/kinect-mocap.md`. Written 2026-12-06, merged and **run in the editor on
2026-12-13**: the mannequins build, play and are hittable in `TestArena`.
What that does not yet cover is the per-zone numbers — see `HitZone.Arm` in
the current-state section.

- **Every body is a generated jointed mannequin** with a real humanoid
  Avatar (`CharacterBuilder`), so any humanoid clip — Mixamo, Kinect,
  store — retargets onto it. `Tools > UnityPB > Humanoid Bodies` (on by
  default) switches back to the capsule; that is the escape hatch.
- **Hitboxes ride on the bones**: 15 per body, fitted by
  `BoneHitboxFitter`, which finds bones by `HumanBodyBones` role and orients
  each box from the rest-pose bone positions, so it fits any humanoid rig
  (`Tools > UnityPB > Fit Hitboxes To Selected Character`). Neck counts as
  torso. Each hitbox is its bone's *first* child on purpose: Combatant
  gathers depth-first and BotVision aims at the first visible part, so this
  keeps bots aiming at the torso rather than quietly going for heads.
- **The model is the hitbox root and the visual**, so elimination and
  spectating hide both with no change to `Combatant`. `PlayerStance` has no
  sets on this body and says nothing about it.
- **Clips go in `Animation/CharacterClips.overrideController`**, which the
  builder creates once and never overwrites. Its slots are keyed by the
  empty clips in `Animation/Slots/`, so those must never be regenerated —
  new GUIDs would silently empty every slot. The controller itself is
  rebuilt each time; the override's assignments are read before it is
  replaced and reapplied after.
- **Placeholder vs clips is all or nothing**, decided in
  `CharacterAnimator.Start`: any non-empty clip turns the Animator on and
  `PlaceholderPose` off. `PlaceholderPose` only understands the mannequin's
  identity-rotation bones; never use it on another rig.
- **The Animator must be `AlwaysAnimate`.** Hitboxes on an Animator that
  culls off-screen freeze, and bots shoot each other off-screen.
- Cast gestures come from `AbilityLoadout.Activations`, a counter watched for
  change rather than an event, which is the shape a `[Networked]` counter has.
- **Over the wire the mannequin is scenery, and the capsules still take the
  hits.** 2026-12-29. `NetPlayer` bodies get the same mannequin and the same
  `CharacterAnimator`, built with `fitHitboxes: false`, and keep the three
  static capsules (legs/torso/head) they already had. Bone hitboxes must not
  go on a networked body yet: it is posed by `PlaceholderPose`, which runs off
  `Time.deltaTime` in `LateUpdate`, so the bones are in a slightly different
  place on every machine and a hit would depend on whose screen you asked.
  They come back with Fusion's lag compensation — known risk 7.
- **`CharacterAnimator` reads an `ICharacterBody`, found with
  `GetComponent`** — the same one-logic-two-adapters shape as `IAbilityBody`,
  and the two adapters are the same two files (`PlayerAbilityBody`,
  `NetAbilityBody`). It used to hold serialised references to
  `PlayerMovement`, `PlayerStance`, `PlayerLook` and `Combatant`, which is
  exactly why a networked body could not be animated: none of those four
  exist on it. Every member is a question, never an instruction.
- Animation stays in `Update()` over the wire rather than moving to
  `Render()`: `CharacterAnimator` is not a `NetworkBehaviour`, and `Update`
  already runs every frame on every machine for every body, which is when a
  pose is wanted. Nothing it reads can reach `FixedUpdateNetwork`.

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

Abilities are **1–4**, or pad right shoulder / X / Y / d-pad up. The press
edge only, and the loadout decides what each slot is — the keys are bound to
a slot, never to a particular ability. Slot 1 is Teleport on the Player
prefab, Wired Reflexes is slot 2, and the rest are empty. See the Abilities
section.

On **touch** there are no ability keys: the HUD slot tiles up the right edge
above jump are the buttons, which is why they sit under the thumb that is
already there rather than in the corners the HUD reference puts them.

`TouchControls` keeps those two things apart deliberately. `IsTouchDevice` is
the input model: resolved in `Awake`, fixed for the session, and what decides
cover picking and the cursor. `Shown` is only visibility, and the **Touch tab
of the debug menu** toggles it live — useful on a phone, where the sticks cover
a third of the screen. Hidden controls are deactivated, not just invisible, so
they are not read either; hiding them does not change how cover is picked. The
component's `Mode` (Auto / Always / Never) overrides the device check.

**`NetworkArena` has its own touch HUD, and the widgets are shared.** Added
2026-12-07, because the networked scene's only input path was
`NetInputCollector` reading a mouse, a keyboard and a pad — so on a phone you
could join a session, spawn a body, and then stand still in it.
`NetTouchHud` builds the same five widgets in the same places and
`NetInputCollector` reads them through the same "shown, not merely present"
gate `PlayerInputReader` uses. What is different is only which way the values
travel: the reader pushes them at a state machine, the collector folds them
into the tick's input.

- **`TouchLookArea` reports a delta now rather than calling `AddLook`.** It
  used to hold a `PlayerLook` and aim the body straight from its drag
  handler, which was wrong twice. `PlayerLook` does not exist on a networked
  body — `NetPlayer` aims through Simple KCC and the look has to be summed
  into the tick — and pushing from a pointer event sidesteps the latch that
  exists precisely because input does not land on the fixed step. Every other
  widget already reported a value and let the reader pull it; this one was the
  odd one out. The units are degrees in a mouse delta's convention (x yaw, y
  screen-up), so `PlayerInputReader` adds it beside the mouse and
  `NetInputCollector` flips it into `NetInput`'s (pitch, yaw), and neither
  knows about the other.
  `TakeDelta` empties the widget, so exactly one reader may call it, once a
  frame. A delta older than a frame is **dropped rather than delivered** —
  otherwise a drag while the menu was open would snap the aim round by the
  whole swipe the moment control came back.
- **The on-screen buttons go on the wire as a level, not an edge**, which is
  the opposite of how `PlayerInputReader` reads the same components. The edge
  is taken on the far side, where `NetPlayer` asks `WasPressed` against the
  previous tick's buttons. Sending an edge would mean sending it for exactly
  one tick, and a tick whose input is lost or late would eat the jump.
- **The controls are off unless there is a body to drive**, and that is not
  cosmetic: on touch there is no Escape key, so the lobby's `LEAVE` button is
  the only way out of a session, and a full-height look surface over it would
  swallow the tap. Deactivated rather than faded, so it raycasts nothing. The
  canvas sits at sorting order 300, under the readout's 400 and the lobby's
  500, so the crosshair draws over the thumb surfaces and the lobby over
  everything.
- **Child order is not load-bearing here**, which is the one way this is
  simpler than `TestArena`'s HUD: there are no cover markers and no ability
  tiles to lose a tap to, so the stack is only "buttons above surfaces". Fire
  does overlap the look area in the bottom right, so that much still matters.
- **A runtime-built HUD has to wire itself before the first `Awake`**, and
  this is the trap worth knowing. `AddComponent` on an *active* object runs
  `Awake` immediately, so a field assigned afterwards is assigned too late:
  `TouchHoldButton` caches its idle colour from `tint` in `Awake` and a button
  wired after the fact goes transparent the first time it is released, and
  `TouchControls` resolves `IsTouchDevice` from `mode` in `Awake` so a mode
  set afterwards is simply ignored. The editor builders never meet any of
  this, because `AddComponent` in edit mode runs no `Awake` at all and the
  values are serialised before play. `NetTouchHud` builds the whole subtree
  **deactivated**, wires it, and switches it on once.
  The wiring itself goes through `RuntimeWire.Set`, shared by both runtime
  HUDs. Reflection, which known risk 2 forbids in *editor* code — and the
  half of that rule which still applies here is the important half:
  **fields only, never properties**. There is no `SerializedObject` at
  runtime and nothing built this way is ever serialised, so the rest of
  risk 2 does not reach.
- **A touch widget belongs to one finger, and none of them did.** Found
  2026-12-13, from Chris seeing the body move suddenly fast on a phone once
  and never on PC — a mouse is a single pointer, so none of this is
  reachable on a desktop. uGUI delivers pointer events **once per pointer**,
  and all three widgets treated every pointer as the same gesture:
  `TouchMoveStick` replanted its origin under a second touch while the first
  was still held, so the first thumb's next drag was measured from the new
  origin and the value could snap from a gentle deflection to full tilt in
  one frame with the thumb never having moved — and the stick's rect is the
  whole left half of the screen, so a palm or a missed reach for crouch is
  enough. `TouchLookArea` summed every dragging pointer, so two fingers on
  the right half turned at double rate. `TouchHoldButton` released on any
  pointer up, so a second finger landing on fire and lifting dropped the
  trigger. Each now claims the first pointer to land on it and ignores the
  rest until that one lifts. **The general rule: any `IPointerDownHandler`,
  `IDragHandler` or `IPointerUpHandler` has to decide whose finger it is
  acting on**, because the handler is called for all of them.

Canvas child order on the HUD is load-bearing. In order: stick, look area,
**cover markers**, fire, crouch, jump, essence meter, ability tiles, round
timer, health bar, weapon tile, crosshair, **catalogue menu**. uGUI picks the later
sibling, so the markers must sit above the look surfaces and below the
buttons, the ability tiles above everything they could be mistaken for, and
the menu last of all because it covers the whole screen. That is why
`TouchControls` holds a list rather than being a parent object.

**Tab** opens the catalogue menu, on the pad the view button, and on touch
the `GEAR` button top-left — there being no Tab key on a phone. It is a
readout, not a shop; see the catalogue menu section.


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


## The round clock

Rounds used to end only by elimination. `RoundManager.roundLength` (180 s)
now also ends one, as a **draw**, and `RoundTimer` on the HUD shows what is
left as m:ss, top-centre.

- **A draw, not "most bodies left wins."** That second rule is a real
  decision about how rounds are played — it rewards sitting on a lead — and
  it is not one to smuggle in behind a clock. Ask Chris before changing it.
  `MatchManager` already scored anything that is not Red or Blue as nothing,
  so a draw needed no code over there; `MatchLogger` now says "drawn"
  instead of "won by None".
- **Set `roundLength` to 0 for no limit**, which is exactly how rounds
  behaved before. That is the escape hatch if a timed round gets in the way
  of testing something.
- **Derived, never counted down.** `RoundTimeRemaining` is
  `roundLength - (Time.time - roundStartTime)`, so nothing ticks it, it
  cannot drift, and under Fusion the only state that has to be `[Networked]`
  is the tick the round started on. Do not replace it with a coroutine or an
  `Update` subtraction: coroutine round timers are on the migration list in
  the design decisions for exactly this reason.
- **Free roam has no deadline**, by design — nothing ends a round there — so
  it gets a **dimmed count-up** instead of a countdown: how long you have
  been at it, not how long you have left. Same for a round length of 0.
  Chris asked for this on 2026-12-06, having found the clock invisible while
  testing alone, which it was: bots are off by default, so every solo
  session is free roam.
  The two modes are deliberately not interchangeable. A countdown is bright
  and warns near the end; a count-up is faint, because nothing happens when
  it gets anywhere, and a clock that *looks* like a deadline and is not is
  worse than no clock. Between rounds the label is hidden outright, since
  neither reading means anything there.
- **Rounded up counting down, down counting up.** The last second of a round
  shows `0:01` for all of itself and `0:00` only when there is genuinely
  nothing left — a clock that reaches zero with a second still to play is
  the usual way for one of these to lie. Counting up, the mirror: the first
  second reads `0:00`, not `0:01`. The text is
  rewritten once a second, not once a frame, because setting text rebuilds
  the mesh; the colour is set every frame, because the low-time threshold
  can be crossed without the second changing.

Top-centre rather than the source's bottom-right, which on touch is where
fire and jump already are — the same mobile clash that moved essence to the
top-left.

## The catalogue menu

**Tab** (pad view button, or the `GEAR` button on touch) opens `BuyMenu`:
four pages — Weapons, Magic, Tech, Types — with every planned thing listed,
what it does, and whether it exists. 4 of 25 are built. It is wired to the
real `AbilityData` assets, so Teleport's cost on the card is Teleport's
actual cost and cannot drift.

**It is a catalogue, not a shop, and that is deliberate.** Chris asked for it
as "a good visual representation of what's left to be built", and the buy
*system* is still undecided in the design decisions below: whether there is
one at all, what the buy window is, how money is earned, whether it carries
over. There is no currency, no purchase and no loadout change here, because
building an economy would be deciding those. **Do not add buying to it
without asking Chris.** What it is instead is the screen a buy menu grows
out of — pages, list, detail card and the two price rows are the parts that
would not change — and a roadmap you can read with the game running behind
it.

- **Every entry is listed whether or not it exists.** A `BuildStatus` of
  Built / Partial / Planned per entry, as a colour down the rows and in
  words on the card, plus a `MISSING` line saying what is actually absent.
  Leaving the unbuilt ones out would make the menu look finished when the
  game is not, which is the opposite of the point. It mirrors the source
  greying out what you could not afford but still letting you read it.
- **Nothing planned has a price.** The manual has no ability costs in it, so
  a number here would be one no decision stands behind; `not costed` is both
  true and more useful, because it says where the balance work is. An entry
  becomes costed by having its `ability` filled in, which is a drag in the
  inspector, not a code change.
- **The names on the cards are the source's, and they are placeholders.**
  Chris chose this on 2026-12-06, over my objection, because nothing here
  has art yet and "Strangle" says what it does in a way "Bindweed" does
  not. He is right about that, and I had made it worse: the source's names
  are mostly plain descriptions — Teleport, Resurrect, Summon, Smoke, Gust,
  Glider are ordinary words — and I had replaced them with evocative ones,
  which is the opposite of readable. The clarity was never coming from them
  being Shadowrun's.
  So every entry also carries **`proposedName`**, the original to swap in:
  Revive, Heal Totem, Snare, Sentry, Cloak, Shove for the magic; Reflex
  Boost, Laser Sight, Scan, Glide, Magic Jammer for the tech; Sidearm,
  Marksman Rifle, Autocannon, Launcher, Blade for five of the weapons. The
  rename is then a column swap rather than twelve naming decisions taken
  again, and what still has to change is data rather than somebody's memory.
  The menu's footer says the names are placeholders, so they cannot ship by
  being forgotten.
  Three of them are what actually matters: **Smartlink** and **Wired
  Reflexes** are Shadowrun's own coinages from the tabletop game, and **Tree
  of Life** has a character of its own. The rest are words nobody owns. What
  is recognisable is the *set* — the same twelve names, in the same two
  categories, in the same menu — so it is the set that has to change, not
  each word. Note that `WiredReflexes.asset` and its `displayName` already
  carried the source's term before any of this, which is the one place it
  has leaked past the menu.
- **Each card has a glyph**, four or five rectangles arranged by
  `GlyphDrawer` from a `GlyphShape` on the entry: an up arrow for Teleport,
  two barrels for the shotgun, an X for AntiMagic. Crude, and the point of
  them is that they cost nothing and need nobody — every image in this
  project is a sprite-less box already. Shapes are named for what they look
  like rather than which entry uses them, so renaming an entry never orphans
  its picture. The four types get silhouettes that differ in build rather
  than detail, because how big a target each one is happens to be the real
  difference between them. They are drawn into a fixed pool of bars that is
  repositioned on selection, never created, because a screen that allocates
  on every click stutters on a phone.
- **It lays itself out.** `BuyMenu` builds its whole UI in `Awake` rather
  than being laid out by `TestArenaBuilder`, which gets one object and five
  references. The row count is a fact about the catalogue, so a builder
  laying out rows would have to guess at it; and every scene here is
  generated and thrown away, so there is nothing to gain from making the
  layout inspectable.
- **Opening it disables `PlayerInputReader`**, which is what stops look,
  fire, movement and the ability keys, and releases the cursor through that
  component's own `OnDisable` — necessary, because mouse look captures the
  cursor and a menu you cannot point at is a menu you cannot use. The
  reader's previous `enabled` value is restored rather than forced true, so
  closing the menu during a round end does not hand control back to a body
  meant to be inert.
- The initial state is settled in `Start`, not `Awake`, because the touch
  open button only exists if `TouchControls` has already worked out the
  device and component `Awake` order is undefined.

## Shooting

**A shot is a trajectory in an array, not a GameObject and not a position.**
Built 2026-12-07 in `TestArena`, with nothing networked — the workflow in the
design decisions working as intended: get the mechanic right here, then make
the storage networked.

**What has been verified, and what has not.** Chris ran `TestArena` on
2026-12-07, before and again after the trajectory rewrite, and five torso
hits kill both times. That covers more than the count suggests: the shot
flies, the sphere-cast registers, and it reaches a `Hitbox` on layer 9 *past*
the Body capsule, so the `hitLayers` that moved to `WeaponData` carried over
right. What it does not prove is the head 2x — torso is 1x, so 20 a hit is
also what an unwired `DamageSettings` produces, and only a head hit's 40 can
tell those apart.

Three pieces, and the split between them is the whole design:

| | |
| --- | --- |
| `Shot` | Origin, velocity, and the tick it was fired on. Numbers only, because Fusion cannot put a reference on a wire. `FireTick > 0` **is** the liveness flag; a separate bool would be a second record of one fact. |
| `ProjectileSim` | Where a shot is, what it hits, when it may fire, what a hit is worth — all as functions of the tick. The pure core, shared by both markers. |
| `Marker` / `NetMarker` | The adapters. Same logic, different storage and different clock: a `Shot[]` and a step counter in `TestArena`, a `NetworkArray<Shot>` and `Runner.Tick` under Fusion. |

- **Position is derived from the tick, never stored.** This is the part that
  is easy to get wrong and I got wrong first. A shot that stores its position
  has that position rewritten every tick — and the array is a `[Networked]`
  buffer, so 32 slots of changing position and velocity is close to **900
  bytes of altered state per tick per shooter**. At 50 ticks a second with
  mobile on the list, that is not a thing to send.
  A trajectory does not change. Origin, velocity and fire tick are written
  once when the trigger goes and once more when the slot is freed, and never
  in between, so delta compression has nothing to send for a shot in mid-air.
  `ProjectileSim.PositionAt` is the closed form over those three numbers and
  the current tick.
  It is the same rule the round clock already follows, for the same reason:
  **derived, never accumulated.** Nothing ticks it so nothing drifts, and a
  re-run of a past tick gets the identical answer instead of a fresh
  approximation of it. Deterministic spread is what made this possible — the
  trajectory is reproducible from the tick, so it never has to be re-sent.
- **The arc moved about 10 cm, and that is the closed form being right.**
  Step-by-step Euler adds a whole step of gravity each time and so falls
  faster, by `0.5 g dt t` — 2.4 cm at a quarter second, 9.8 cm at one. Arena
  flights are about a second. The closed form is the more correct of the two.
- **The cast is of the step, not of the position.** A ball at 60 m/s covers
  1.2 m in a 50 Hz tick, so testing only where it has arrived could put it
  the far side of a thin wall without it ever having been inside one.
  `StepHits` casts `PositionAt(tick - 1)` to `PositionAt(tick)`, and because
  both ends come out of the same function the segments are exactly
  contiguous — there is no seam for a shot to slip through, which an
  incremental version can produce if the cast and the move ever disagree.
- **Whoever simulates casts; only the state authority believes the hit.** The
  cast is what stops the ball at the wall, and a shot visibly carrying on
  through one is wrong on any machine, so a client predicting its own fire
  casts too. What it must not do is apply the damage. Same split as
  `NetHealth`.
- **`Shot` implements `INetworkStruct`, behind `UNITYPB_FUSION`.** Fusion's
  weaver refuses a struct in a `NetworkArray` without it — *"Structs need to
  implement either INetworkStruct or INetworkInput"*, from
  `Fusion.CodeGen.cs` itself. It is a bare marker with no members. The define
  guard is there because `TestArena` has to keep compiling with the SDK
  absent, which is what `FusionDefineToggle` arranges; both directions are
  checked.
- **Fire timing is an absolute time written only when a shot goes.** Not a
  cooldown counted down per tick — that would be a float changing every tick,
  exactly the cost the trajectory design exists to avoid.
  And the interval is **added** rather than the time being reset to now plus
  an interval, which is a real bug fixed rather than ported. Resetting throws
  away however far past the deadline the tick landed, so the fire rate
  depended on the step size: 8 shots a second came out as 72 in ten seconds
  at 50 fps, 75 at 60, and **67 at 20**. Adding carries the remainder and
  gives 80 at every step size tested.
- **Adding needs the debt bounded, and the bound was wrong: a tap shot
  twice.** Found by Chris 2026-12-07, after everything else here was working.
  A marker idle for a minute owes a minute of shots, so adding the interval
  has to be floored somewhere. The floor was `simulationTime - interval`,
  which after any idle gap resolves to **exactly `simulationTime`** once the
  interval is added back — and the gate is `simulationTime < nextFireTime`, so
  the very next tick is already past it. Every burst therefore opened with two
  shots one tick apart, then settled into the right cadence.
  The floor is now the other side of the comparison: add the interval, and if
  that still leaves the deadline at or before now, put it a full interval past
  now. One shot per tap, the remainder still carried, the debt still bounded.
  **It survived its own test because the test started the clock at zero**,
  where `nextFireTime` of 0 is above `simulationTime - interval` and the floor
  never applies. In play the tick clock is tens of seconds in and the floor
  always applies. Re-run at tick 600 and tick 30000 it fails immediately: two
  shots from a one-tick tap at 60 Hz, one shot at tick 1. **So start a timing
  test's clock somewhere other than the origin** — zero is a special case for
  anything that compares an absolute time against a stored one, the same way
  it was a fixed point of the spread hash two bullets down.
  Both markers got the fix from one edit, `ProjectileSim` being shared, which
  is the arrangement earning its keep: `TestArena` had the same double and
  nobody had noticed.
- **`radius` and `hitLayers` are on `WeaponData`**, having been on the ball
  back when the ball simulated. `hitLayers` is Default + Hitbox and
  deliberately **not** Body: a shot has to pass through the capsule a body
  walks around in to reach the hitbox inside it. Both keys are written into
  `Marker.asset` explicitly. Unity does keep a field initializer for a key
  that is absent from an asset — which is why `damage: 20` works without
  being in that file — but a `hitLayers` that came out 0 means **no shot
  hits anything**, and that is not a failure to leave resting on
  deserialisation behaviour.
- **Spread is a function of a seed, not a roll.** `WeaponSpread.Rotation`
  is pure: same seed, same shot, on every machine and on every re-run. The
  seed is the fire tick. `UnityEngine.Random` could not be used on two
  counts — what it returns depends on how many times anything else called it
  first, and Fusion re-runs past ticks, so a re-run that rolled fresh
  numbers would correct a shot into a different shot.
  Zero is a fixed point of the hash, so seed 0 returned the exact bottom of
  the range until the seed was offset — the first shot of every life going
  to the exact corner of the cone. Found by running it over its first few
  inputs, not by reading it, which is the argument for a throwaway console
  test of anything that looks like arithmetic.
- **`Paintball` is a view and nothing else** — 23 lines, one method,
  `MoveTo`. `ShotViews` owns one ball per slot and is shared by both markers,
  because drawing is the half that is local on every machine. A slot with no
  ball spare is not an error: the shot flies and is not drawn. The simulation
  must never depend on the pool, because the pool is local and the
  simulation is not — which is why the split is this way round and not the
  other.
- **`maxShotsInFlight` (32) is a ceiling, and a full buffer drops the
  shot** rather than reusing the oldest slot. Under Fusion this is the size
  of a networked array, so it has to be a number; and hitting it means the
  fire rate and the lifetime together allow more shots than the buffer
  holds, which is a number to fix rather than something to paper over by
  deleting a shot in flight.
  Peak in the air at 8 a second with a 3 second life is **25**, measured.
  I first set the ceiling to 16, which would have dropped nine shots of any
  burst that hit nothing — and would never have shown up in normal play,
  because almost every shot hits something inside a 58 m arena in about a
  second. Firing at the sky is what finds it. `Marker` warns at startup,
  with the numbers, if the ceiling is below what the weapon can produce.
- **The trigger is both a level and a latch.** An automatic weapon fires on
  the level, but the states set the trigger from `Update` and set it back to
  false there too, so a tap shorter than one fixed step would be dropped
  entirely. Same arrangement as `AbilityLoadout`, for the same reason, and
  it goes away with the adapter.
- **Tick 0 is never fired on**, because `Shot` uses a `FireTick` of zero to
  mean an empty slot. `Marker`'s stand-in counter starts at 1 for that
  reason.

### Over the wire

> For the **index** rather than the reasoning — every `[Networked]` property,
> every `NetInput` field and `NetButton` bit in one table, which callback
> runs where, and the bump checklist — see
> [docs/network-layers.md](docs/network-layers.md). Keep it in step with any
> protocol bump.

`NetMarker` is the second adapter over the same core, not a second
implementation of it — so if the two ever disagree about how a shot flies,
the bug is in one of the two adapters and not in `ProjectileSim`.

**Three roles, and the difference between them is the whole of the netcode
here.**

| | |
| --- | --- |
| state authority (the host) | Simulates, and is the only one that may apply damage. |
| input authority (the shooter) | Simulates too, predicting its own fire so the gun answers the trigger without waiting for a round trip. Its hits are drawn but not believed. |
| everyone else (a proxy) | Simulates nothing — it would be a second, disagreeing simulation of state it does not own. Reads the trajectories and draws them in `Render`. |

- **Drawing is in `Render`, on every machine, proxies included.** A proxy
  never runs `FixedUpdateNetwork` at all, so drawing there would make other
  people's shots invisible. It is the same three lines everywhere because a
  position is derived and not stored: there is nothing to read off the
  simulation, so the view is computed from the trajectory whenever it is
  wanted.
- **Cosmetics are guarded by `Runner.IsForward`.** Fusion re-runs past ticks
  when the host's answer arrives, and an unguarded `EventBus` raise would
  splatter the same wall again on every correction. The damage needs no such
  guard, because only the host applies it and the host never re-simulates.
- **Expiry is judged locally rather than waited for.** The host clears a slot
  when a shot outlives its lifetime, but that answer takes a round trip, and
  a ball is not worth drawing for a round trip after it should have gone.
- **A shot cannot hit its own shooter**, and this is not tidiness. The muzzle
  hangs off the camera pivot, so looking down puts it inside your own body
  and the shot would land on your own legs. `SphereCast` hides half of it by
  design — it does not report a collider the sphere already overlaps at the
  start, which covers the torso the muzzle is inside and not the legs below
  it — so the bug only appears when you aim at your feet. `StepHits` takes
  the shooter and discards a hit on it. Both markers pass it, so `TestArena`
  is fixed too.
- **The body is on the Body layer (8).** Without that the KCC's own collider
  sits on Default, which is in the weapon's `hitLayers`, so every shot would
  stop on the capsule and never reach a hitbox — the zones would silently
  never fire and every hit would read as a torso hit.
- **One hitbox set, not three.** `NetPlayer` has no stances, so there is
  nothing to switch between; `TestArena`'s standing/crouched/prone sets come
  across when stances do. Feet are at y 0 here, unlike `TestArena`'s bodies,
  whose pivot is their centre.
- **`NetMarker` finds the pool itself**, in `Awake`. A prefab cannot hold a
  reference to a scene object and these bodies are spawned at runtime by
  `NetworkRunner.Spawn`, so the per-instance wiring `TestArena` uses is not
  available. No pool means shots fly undrawn, which is the right way round.
- **`NetTestHud` is top-right, and exists so this can be checked at
  all.** The debug HUD is a `TestArena` thing — it hangs off the roster, the
  rounds and the bots, none of which are networked — so without it you can
  fire, see a ball, and have no way of telling whether anything was hurt.
  It reads **`Health`, not `NetHealth`**, and that is the point rather than a
  shortcut: on a client `Health` holds whatever `NetHealth` last mirrored
  into it, so a number that moves there is proof the mirror works. Wired to
  the networked property directly it would have read correctly whether or not
  the mirror did anything.
- **Touch controls are in `NetworkArena` now**, so the networked game can be
  played on a phone: `NetTouchHud` builds them and `NetInputCollector` reads
  them into the tick's input. See the controls section for the whole of it,
  including why the buttons go on the wire as a level and the one trap a HUD
  built at runtime has that a generated one does not.
- **Nothing respawns an eliminated body in `NetworkArena`.** A body that
  reaches 0 stays `OUT`. `RoundManager` and free roam are `TestArena` only.
- **Only the focused window sends input**, because `NetLauncher` sets
  `inputCollector.Active = playing && Application.isFocused`. Testing two
  peers on one machine therefore means shooting from whichever window has
  focus and watching both readouts — which is enough, and is why
  `runInBackground` is on.
- **The aim is carried with the input as an absolute, and never rebuilt from
  deltas.** This has been wrong twice, in two different ways, and the second
  is the more interesting.
  First the muzzle was a child of `NetPlayer`'s camera pivot, which is
  pitched in `LateUpdate` behind a `!HasInputAuthority` early-out — so on the
  host every remote player's pivot sat at zero pitch and their shots were
  fired level however they were aiming.
  Fixing that by reading the KCC's look rotation instead was better and still
  wrong. `AddLookRotation` **accumulates**: the host's idea of a client's aim
  is the running sum of every delta it received, the client's is the sum of
  every delta it sent, and any input lost, repeated or re-simulated drives
  those apart **permanently**, because there is nothing absolute to resync
  to. `NetInput`'s own comment accepts that for the view — "a dropped input
  costs a little aim" — and it is right to. For shooting it is not
  survivable: the host decides damage, so the shot lands where the host
  thinks you were pointing.
  It showed as a client having to plaster the host in paint for one hit to
  count, **while the client's own screen showed the paint landing on the
  body**. The client's cast hitting and the host's, from a drifted angle,
  missing.
  So `NetInput` carries `Aim`, the absolute pitch and yaw, and both machines
  build the same rotation from the same number. Movement keeps using the
  delta, which is PR 2's decision and still right for a view.
  The general rule, and the one worth keeping: **an accumulated value is not
  a shared value.** It is fine where drift is cosmetic and fatal where two
  machines have to agree.
  `NetMarker.WarnIfAimHasDrifted` compares the two on the host and says how
  far apart they are, because a fix for something invisible should leave
  behind a way to see it.
- **The arc is steep, and that is the weapon rather than a bug.** 60 m/s
  under full gravity, so aiming dead level at a torso centre:

  | range | drop | hits |
  | --- | --- | --- |
  | 10 m | 0.14 m | torso |
  | 15 m | 0.31 m | torso, low |
  | 20 m | 0.55 m | legs |
  | 30 m | 1.23 m | ground, short |
  | 40 m | 2.18 m | ground, short |

  `NetworkArena`'s field is 30 x 50 m, so most of it is past the range where
  aiming level works, and **it had no crosshair at all** — which is most of
  why the host's shots "did not register" even though nothing was broken
  about them. `NetTestHud` draws one now. Whether 60 m/s under full gravity
  is the right arc is a weapon-tuning question for Chris and not one to
  settle by quietly changing gravity; the numbers are above so the choice is
  informed.
- **The muzzle is centred.** It was 0.2 m to the right, and a sideways offset
  fired parallel to the view stays that far off the crosshair at every range
  — two thirds of the margin on a 0.6 m torso, spent for nothing, there being
  no gun model for it to line up with.
- **Splats are in `NetworkArena` now**, and were simply missing before — the
  `SplatManager` and its prefab are `TestArena` things that nothing had
  carried across, so hits left no mark at all.
  One limit worth knowing: splats come from `EventBus<PaintballHit>`, which
  is raised by whoever simulated the shot. The host sees everyone's, a client
  sees its own predicted ones, and **neither sees a splat from a shot it did
  not simulate**. Closing that needs the hit sent to proxies, or proxies
  casting locally for drawing. Enough to read a fight by; not the whole
  answer.
- **`NetTestHud` says `HOST` or `CLIENT`.** Damage is the host's to decide, so
  a wrong number means different things on the two peers, and a bug that only
  bites a client is invisible if you cannot tell which one you are looking at.
  That is not hypothetical: the pivot bug above was exactly such a bug.
- **The weapon and the zone multipliers are shared assets, not copies.**
  `Marker.asset` and `DamageSettings.asset` are loaded from
  `_Project/Settings` by both builders, because those numbers are facts about
  the game rather than about a scene. They are generated by
  `TestArenaBuilder`, so a clone that has only ever built the network arena
  will not have them — which is why both loads warn rather than assume.
- **Escape is the way out, and the lobby has a QUIT button.** Added
  2026-12-07 because there was no way out of a running session at all. The
  `LEAVE` button had been on screen since the lobby was built and could
  never be clicked: mouse look locks the cursor, a locked cursor cannot
  press a uGUI button, and the only thing that ever released it was
  `OnShutdown` — which you needed the cursor to reach. Chris found it with
  alt+F4. **Escape** (pad Start) now toggles out of the body: input off,
  cursor back, `LEAVE` clickable, Escape again to play. Same bargain
  `BuyMenu` strikes in `TestArena`, for the same reason. Nothing is paused,
  because nothing here can be — the simulation is the host's. The cursor is
  now set both ways round rather than only to `Locked`, which is what
  stranded it. Touch never locks the cursor and has no Escape key, so its
  hint says something else.
  **And the panel is no longer on screen while you play. 2026-12-13.** It
  used to be, deliberately, so that somebody would discover Escape hands the
  cursor back — and it cost far more than it bought. The panel is 460 x 352
  anchored **top-left**, which is exactly where the essence meter sits at
  (44, −44), and the lobby canvas is 150 sorting orders above the ability
  HUD. So the meter was drawn and then painted over. Chris found it from the
  front: *"the magic might be showing but its behind the leave UI element"*.
  Now the panel is up only when the menu is, and playing shows a 74 x 36
  chip plus one dim line of ping and player count. The chip goes exactly
  where `TestArena`'s `GEAR` button goes, beside exactly the same meter,
  because that corner is already proven clear.
  **The chip is not the same control on the two devices**, and this is the
  shape to copy rather than argue with: on touch it is a *button* that opens
  the menu, because there is no Escape key and it is the only way out; on
  desktop the cursor is locked while you play so nothing there can be
  clicked, and it is a *hint* that names the key. One rect, two captions,
  which is what `HintFor` was already doing for the text.
  Ping and the count stay visible rather than going behind the menu with
  everything else — they are what tells a broken connection from a
  mismatched build, and `N in` is how you know anybody else is there.
  keeps four `[Networked]` ints written by the state authority — fired,
  struck, landed, dropped — and the shooter keeps its own fired/landed pair
  locally, prediction included and never corrected. `NetTestHud` shows two
  lines of it. **The gap between the two pairs is the diagnostic**, not
  either number:

  | reading | what it means |
  | --- | --- |
  | you 20, host 20, 4 hit | the host's cast disagrees with yours |
  | you 20, host 6 | the input never reached the host |
  | host 20 struck, 4 hit | the shots land on something that is not a body |
  | `DROPPED` above 0 | the buffer filled and the shot never flew |

  They exist because "it registers, but not every shot" has at least four
  causes that are identical from behind the gun, and guessing between them
  cost two rounds of fixes. They cost nothing per tick — they change when
  the trigger goes or a shot lands and at no other time, which is the same
  argument the trajectory design rests on.
- **The body's own collider must not be on a layer the weapon shoots, and
  `SimpleKCC`'s was.** This is the bug that ate three rounds of debugging,
  found 2026-12-07 by the counters. The KCC does **not** keep a collider on
  the prefab: it builds one at runtime, as a child called `KCCCollider`, on
  whatever layer `_settings.ColliderLayer` names — and that default is **0,
  Default**, which is in the weapon's `hitLayers` of 513. So a capsule of
  radius 0.35 was wrapped round the whole body and **stopped every shot
  before it reached a hitbox**. `root.layer = BodyLayer` never covered it,
  because the collider is a runtime child and not the root.
  **It was invisible because it looks exactly like working.** The shot stops
  at the body; the splat is parented to whatever was struck, so paint appears
  on the torso; and no damage is applied, because a `KCCCollider` is not an
  `IHittable`. "I can see I'm hitting the torso" and "0 hit" were the same
  event, which is why it read for weeks as the netcode losing hits.
  It also explains the one spot that worked: the only geometry outside the
  capsule was the four vertical corners of the torso box — half-extents
  (0.3, 0.2) is 0.36 from the axis against the capsule's 0.35 — so a **1 cm
  sliver at each corner was the entire hittable surface of a player**.
  `NetworkArenaBuilder` now writes `ColliderLayer` to Body (8) and adds Body
  to `CollisionLayerMask` so players still block each other. **The general
  rule: any collider an addon or a component creates for itself has to be
  checked for its layer, because nothing on the prefab shows it.**
- **`NetMarker` says what the last shot struck**, name and layer, on
  `NetTestHud`. The three lines that would have found the above in ten
  seconds: once the counters say "struck but did not hit", the only question
  left is *what*. It also logs an **error** at the first `Render` if anything
  on the body sits on a layer the weapon shoots and is not a hitbox — an
  error rather than a silent fix, because code quietly disagreeing with the
  inspector is how the next invisible bug starts.
- **`NetworkArena`'s hitboxes are capsules the width of the body.** Changed
  2026-12-07 at Chris's request, with the shape read off `HitboxView`: legs
  r 0.35 h 0.9 at y 0.45, torso r 0.35 h 0.7 at y 1.15, head a 0.22 sphere at
  y 1.6. They were boxes 0.4 m deep inside a 0.7 m capsule, which is right
  from dead ahead and wrong from every other angle — from the flank nearly
  half the visible width was not hittable, and in a fight you are at every
  angle in between. A capsule of the same radius has no best side.
  They overlap on purpose so no band of body belongs to no zone; where two
  meet, `SphereCast` returns the nearer surface and the wider shape wins, so
  the torso shields the head below y 1.5 and a headshot means aiming at the
  head. **The head stays narrower than the silhouette** (0.22 against 0.29 at
  that height) because it is worth double and should cost something to hit.
  A `CapsuleCollider` whose height is below twice its radius collapses to a
  sphere, so 0.7 is the torso's floor rather than a choice.
  **`TestArena` still has the old boxes**, per stance, and the same flank gap
  in its standing set. It works — five torso hits kill — because a
  `CharacterController`'s collider is on the root and therefore on layer 8,
  so nothing there ever shielded the hitboxes. Bringing its standing set
  across is a small job nobody has asked for yet.
- **`HitboxView` draws a body's hitboxes coloured by zone**, reading the
  colliders rather than being told their sizes so it cannot drift out of step
  with them. Transparent, because an opaque box answers "where are the
  hitboxes" and the question is "how much of what I can see can I hit". On in
  `NetworkArena`, off in `TestArena` (tick it in the Hierarchy; no rebuild
  needed), and off on your own body — the hitboxes are not children of the
  visual, so hiding the body left them behind and your own torso sits in
  front of your own eyes.
  It uses **`DestroyImmediate`** on the primitive's collider, and that is not
  a style choice. `CreatePrimitive` always brings one, `Destroy` only queues
  it for the end of the frame, and in between the zone view is a solid
  collider on layer 0 — in the weapon's `hitLayers`. A shot in that frame
  stops on the debug view instead of reaching the hitbox under it. One frame
  is the worst length of time for that bug to last: unreproducible, and the
  symptom is a shot that did not count. `NetMarker`'s collider check caught
  it on the first run, which is the check earning its keep.
- **Splats are the size of the ball, not the size of the body.** 0.1 to
  0.16 m as of 2026-12-07, down from 0.3 to 0.6, which was wider than the
  torso hitbox they were usually drawn on. A splat that covers the body can
  only say that the body was hit, and the one thing a mark is good for is
  saying *where*. Written into both builders explicitly rather than left to
  the field initialiser, because the committed scenes hold the old value and
  a serialised value beats an initialiser — the same trap as `hitLayers`.
- **The 45 m range lane is in `TestArena`'s range room**, not in
  `NetworkArena` where it was first built. Marked every 5 m with a numbered
  post, tall at each ten, with a band at exactly 1 m up each tall post to read
  drop against. Chris asked for it and the arc is why: 0.14 m of drop at 10 m
  against 2.18 m at 40 m, and falloff full to 25 m and half past 60, none of
  which can be checked by eye in an empty field. Nothing on it has a collider:
  a stripe you can shoot is a stripe that stops shots. The numbers are the
  distance from your **feet** on the firing line, not from the muzzle, which
  is 0.45 m further forward and 1.6 m up — about 4% at the 10 m mark, so read
  falloff by it and do not go hunting the difference. It moved because a
  weapon gets proved in `TestArena` first and only then asked to survive a
  wire, and in `NetworkArena` the lane competed with the cover for floor
  space. See the range room section.

## The range room

Built 2026-12-13, at Chris's request: a 12 x 54 m hall west of the field with
a 45 m lane down it, a target that can be put anywhere on that lane, and a
screen that says what the last shot hit. Reached by walking out through the
opened west wall and along a corridor — the mirror of the building to the
east, and a child of `Field` for the same reason: that `NavMeshSurface`
collects its children, so one bake covers field, corridor and hall.

**Why a room rather than a corner of the field.** Every weapon number worth
knowing is a function of range — falloff is full to 25 m and half past 60,
and level aim drops 0.14 m at 10 m against 2.18 m at 40 m — and reading one
off means putting the target at a known distance rather than pacing it out.
A bot that shoots back is noise when the thing being measured is a number.

- **The target is a body on `TeamId.None`, and that is the whole trick.**
  `Team.AreEnemies` treats `None` as hostile to both sides, so every shot
  lands; `RoundManager` skips `None` when it builds a roster and ignores an
  elimination from outside it. So the dummy never ends a round, never breaks
  free roam, and needs no flag of its own. The plan had said this would need
  a dummy flag or its own scene. It needed neither, and that is worth
  remembering before adding a flag to something else: **check what the team
  rules already say about `None`.**
- **It is a T-pose on purpose.** The dummy gets the mannequin with its
  `Animator` switched off, which leaves it in the pose its hitboxes were
  fitted in. Arms straight out are clear of the torso, so `HitZone.Arm` is
  reachable by aiming at an arm — which is the first time anything in the
  project could produce an arm hit. A test instrument that moved would be
  measuring itself.
- **The board does not work out the damage.** Both markers call
  `IHittable.TakeHit` *before* they raise `PaintballHit`, so by the time
  `TargetDummy` hears the event `Health` has already settled the number, and
  the drop in `Health.Current` **is** the damage that was applied — falloff,
  zone multiplier and all. Recomputing it from `DamageSettings` would be a
  second opinion that could disagree with the body's own, which is the one
  thing a test instrument must never do. The zone comes off the `Hitbox` that
  was struck, which is exactly what the cast reported as its target.
- **Two readouts, because one cannot be in both places.** The board is at the
  firing line, where the shooter stands and can read small text: zone, damage,
  distance, health, and the per-zone tally. The far label is one word in 1.8 m
  letters on the wall behind the target, readable at 45 m, where a line of
  statistics would be a grey smudge. Zone colours match `HitboxView`'s, so
  with the zone draw on, the box that lit up and the word on the board confirm
  each other instead of having to be cross-read.
- **You work the range by shooting it.** Nine distance plates, plus `CLR` and
  `UP`, on the east wall at the firing line. Not buttons: mouse look captures
  the cursor while you play and a captured cursor cannot press a uGUI
  control — that is exactly the bug that left `NetworkArena`'s `LEAVE` button
  unclickable, and a world-space canvas in here would have inherited it. A
  plate needs no input code at all, and behaves the same on a phone as on a
  desktop because the trigger is the trigger on both. They sit where you have
  to turn right to hit them, well clear of anything downrange.
- **The dummy stands itself back up** three seconds after being put down, and
  keeps its tally through it, because how many shots it took is usually the
  measurement. `CLR` clears the tally; a round start heals it, as it heals
  every body.
- **Distances are from the firing line to the target's feet**, which is what
  the posts say — not the distance the shot flies. The muzzle is 0.45 m
  forward of your toes and 1.6 m up, so a shot at the 10 m mark travels about
  9.6 m to a torso. About 4%: read falloff by it, don't go hunting it.
- **Turn bots on and they will shoot the dummy too**, `None` being an enemy of
  both sides. Bots are off by default and the dummy is behind a wall out of
  the corridor's sightline, so this has to be gone looking for — but it is why
  the room exists, and if a tally climbs on its own that is what happened.
- The floor runs unbroken from the field to the hall. An earlier version of
  the corridor stopped 0.75 m short and left a hole across the doorway, which
  with no kill floor is not a cosmetic gap but an `OutOfBounds` elimination
  for walking to the range.

## Damage, and the 100-point body

`Health` was a hit counter — `maxHits = 1`, so one of anything killed. It is
**100 points** as of 2026-12-06, which is the design decision and the thing
six of the ten remaining abilities and all four character types were waiting
on: there is no "frail" type and no healing worth having while every body
dies to exactly one of everything.

**A hit's damage is multiplied twice, in two different places, on purpose.**

- **Range falloff is the weapon's**, applied by `Paintball` at impact, because
  the projectile is the only thing that knows how far it flew. `WeaponData`
  carries `damage`, `fullDamageRange`, `falloffRange` and `minimumFraction`,
  and `DamageAt(distance)` is linear between the two ranges and flat outside
  them — enough shape to tell a shotgun from a rifle with no curve asset to
  keep in step. The marker is 20 damage, full to 25 m, half past 60 m.
- **The zone multiplier is the body's**, applied by `Health`, because the
  hitbox is the only thing that knows where the shot landed. They live in one
  shared `DamageSettings` asset: head 2x, torso 1x, legs 0.85, arms 0.75, and
  a floor of 1 so a shot that connects always costs something.

**`HitZone.Arm` is reachable only on the humanoid body.** The capsule body
(still there behind `Tools > UnityPB > Humanoid Bodies`) is three boxes per
stance and has no arms; the mannequin has an arm hitbox on each upper arm,
forearm and hand.

Keeping them apart is what lets a hit read as "18 at 34 m, head" rather than
one number with no account of where it came from. `PaintballHit` carries
`Damage` and `Distance` for that reason.

**The zone multipliers are shared, not per-weapon.** "A headshot is worth
double" is a rule about the game, not about the gun, and it is the kind of
thing a player learns once and then relies on. Per-weapon zone behaviour
would let a shotgun and a rifle disagree about what a head is: a balance
lever nobody asked for and a rule nobody could learn. If one weapon ever
genuinely needs its own, it can carry an override.

**They are named fields, not a `float[]` indexed by `HitZone`.** That array is
known risk 8 waiting to happen — Unity serialises an enum as its integer, so
it would silently repoint itself the day anybody inserts a zone. A switch over
names survives a reorder.

**Three ways in, and the split between them is the point.**

| | |
| --- | --- |
| `TakeHit(hit, zone)` | A shot. Owns the friendly-fire rule, applies the zone multiplier, and is still the `IHittable` entry point `Hitbox` forwards to. |
| `ApplyDamage(amount, cause, zone)` | Damage with no shot behind it. No team check, no zone multiplier: the amount is final. Returns whether it was the call that killed. |
| `Eliminate(cause, zone)` | Straight to zero, `cause` optional. Unchanged, because `OutOfBounds` depends on it. |

The team check stays up in `TakeHit` rather than moving down into
`ApplyDamage` **deliberately**: lower down it would make Wired Reflexes'
surge refuse to hurt its own caster, which is precisely what that ability is
for. For the same reason `ApplyDamage` applies no zone multiplier — a fall
does not hit you in the head, and an ability that costs its caster health
means that much health, not that much times wherever its own hitbox is.

**`ApplyDamage` is what fall damage wants**, with `PlayerMovement.LastFallDistance`,
and it is the one piece that was missing. There is still no fall damage: the
channel exists and nothing uses it yet.

**`Heal` exists; passive regeneration does not**, by decision. Healing comes
from abilities, pickups and teammates. `Heal` will not revive a body that is
already out — coming back is the downed/revive system's job, not a side
effect of being healed.

`Health` reads no Unity time, rolls nothing random and allocates nothing, so
it ports to `FixedUpdateNetwork` with `current` becoming `[Networked]` and no
other change.

**On the HUD.** `HealthBar`, bottom-centre, is a track with a fill over it and
the number beside it; the track showing through *is* the damage taken, so
there is no second driven fill. Quarter marks at 25/50/75 turn "about half"
into "two more of those". It is **not** bottom-right where the source puts it,
for the usual reason: that is fire and jump on touch. It is a bar and not the
essence meter's pips because essence is spent in whole named amounts and
damage is not — 20 from a torso hit, 40 from a head, 17 from the same gun at
forty metres would all round into the same picture. The debug Players panel
shows every body's hp, which is how you watch a bot wear down.

**20 damage is a test number, not a balance proposal.** Five torso shots or
three headshots: deliberately slow, so zones, falloff and healing are all
visible in one engagement where a two-shot kill would hide every one of them.
The real weapons are nine catalogue entries and none of them is costed.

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


## Abilities

The foundation is in. Two of the twelve are written — **Teleport** and
**Wired Reflexes** — and they were chosen to pull in opposite directions:
one moves the body in a single instant, the other changes what the body is
like for as long as it is held. The shape they set is meant to make the
other ten cheap, so prefer extending it to working around it.

**One pool, three bands.** `Essence` holds `Available`, `Depleted` and
`Reserved`, and refills toward a *ceiling* of `capacity - reserved` rather
than toward capacity. Reserving essence therefore takes capacity away
rather than imposing a wait, which is the trade-off the whole design rests
on. Capacity and regen are serialised on the component now and move to the
type data at step 4. **There is no cooldown and must not be one**: see the
design decisions.

**An ability is an asset.** Subclass `AbilityData`, override `Activate`,
make the asset. `AbilityLoadout` never learns what any ability is, so
nothing grows a switch as abilities arrive. The asset is **shared by every
body that has it assigned, on both teams** — so it must hold no per-body
state. Everything it needs arrives in `AbilityContext`; anything that has
to persist belongs in the loadout, which is per body.

**`Activate` may refuse.** Return false and the cost is handed straight
back. Teleport uses this when there is nowhere to land. Charging for a cast
that visibly did nothing is the worst way to lose a pool.

**The netcode seam was cut first and then used, which is the point.**
`AbilityLoadout.Simulate(presses, move, deltaTime)` is the whole of the
gameplay: it takes its input and its delta as arguments, reads no Unity time,
allocates nothing, and is the only thing that mutates state. `FixedUpdate`
and `Update` around it are `TestArena`'s adapter — `FixedUpdate` feeds it
latched presses, `Update` only writes the debug HUD. Over the wire
`NetAbilityLoadout` calls the same method from the tick with the tick's
buttons and `Runner.DeltaTime`, and **the component stays a plain
MonoBehaviour**: a networked body simply disables it so its `FixedUpdate`
does not also run. Keep new ability code on the right side of that line: no
`Time.deltaTime`, no `UnityEngine.Random`, no coroutines.

Presses are latched rather than read because input lands in `Update`, which
does not line up with the fixed step; a tap between two steps would
otherwise be dropped. Over the wire the latch is `NetInputCollector`'s
instead — "a button counts as held if it was held in any of [the frames]" —
which is the same latch on the other side of the seam.

### What a cast looks like

Added 2026-12-29, because both abilities were **invisible**. Chris: the
teleport "feels like its a bug rather than feature, same with the other one,
its only because i know what to expect i know its working". A body moving
eight metres between two frames with nothing to say why is exactly what a
dropped packet looks like, and a 1.25× speed multiplier is not something
anyone can see without a reference.

- **`AbilityEffects` is presentation and nothing else.** It reads the loadout
  and the body and writes nothing either will read back; delete it from a
  body and the game is identical. Nothing in it is deterministic and nothing
  needs to be — every machine draws its own.
- **It runs in `LateUpdate`, not `Update`.** The blink's streak is drawn from
  where the body was to where it is, so everything that moves the body this
  frame has to have finished: TestArena's `CharacterController` moves in
  `FixedUpdate`, and a proxy's position is interpolated in Fusion's `Render`.
  `Update` would be a race that happens to work on the host and not a client.
- **`AbilityLook` on the asset says which effect to play**, never the
  ability's C# type. The point of `AbilityData` is that ability twelve is a
  subclass and an asset and nothing else; a presentation component full of
  `is TeleportAbility` would quietly undo that.
- **The arrival end of the streak follows the body for `blinkSettle`
  seconds.** This is the one non-obvious bit. On the machine that owns the
  body a teleport is one frame's eight metres; on every *other* machine the
  KCC interpolates it across a frame or two, so a single-frame delta can fall
  under the minimum and draw nothing — for exactly the players who most need
  to see what happened. Bounds either side keep it honest: under
  `blinkMinimum` is movement, over `blinkMaximum` is a respawn or an
  out-of-bounds recovery, and both draw nothing.
- **The surge is driven by the running mask, not the cast counter**, so a
  body that was already surging when you joined reads correctly.
- **The camera is the test for "is this me"** on both kinds of body: exactly
  one body per machine has an enabled `Camera` in its children. That is what
  gates the FOV punch and the vignette, which are the owner's cues; the trail
  is on the body, so it works on a proxy with no camera and no HUD.
- **Everything is generated** — `LineRenderer`s, a `TrailRenderer`, and a
  64×64 vignette texture written a pixel at a time. The one thing that cannot
  be made at runtime is the material: `Shader.Find` returns null in a build
  for a shader nothing references, so `EffectAssets` generates it as an asset
  the prefabs point at, which is the reference that makes the shader ship.

**Not done, and deliberately:** there is still **no audio anywhere in this
project** — no `AudioClip`, no `AudioSource`, no mixer. Sound is half of what
makes an ability feel like one, and adding the first of it is its own
decision (procedural clips, or real assets, plus volume settings and a mobile
budget) rather than something to slip into a visual change. **Refusal
feedback is also still missing over the wire**: `AbilityLoadout.lastRefusal`
only reaches the debug HUD, and a client cannot tell a refused cast from
latency.

### Abilities over the wire

**Built 2026-12-13.** Essence, the loadout, Teleport and Wired Reflexes all
run in `NetworkArena`. What follows is what had to change and why; the
`CharacterController`-shaped plan that used to be in this section is done.

**An ability talks to a body, not to components.** `IAbilityBody` is the
seam, and it is the shape `ProjectileSim` already uses for shooting: one
piece of logic, an adapter either side. An ability reached straight into
`CharacterController`, `PlayerMovement`, `PlayerStance` and `Combatant`, and
the networked body has **not one of the four** — PR 2 replaced
`PlayerMovement` rather than porting it. So Teleport could not have moved a
networked body whatever was wired into its slots.

| | |
| --- | --- |
| `IAbilityBody` | Where the body is, whether it fits somewhere, whether it is grounded, crouched or out; move it, scale it, hurt it. Narrow on purpose, and nothing on it hands back a component — handing back a `CharacterController` is how we got here. |
| `PlayerAbilityBody` | `TestArena`'s adapter. Holds every reference the loadout used to carry, the cover refusal included. |
| `NetAbilityBody` | `NetworkArena`'s. `kcc.SetPosition` where the other moves a transform, `kcc.ResetVelocity` where it calls `CancelFall`, and the KCC's own `Collider` for the "would I fit" probe. |

If teleport ever behaves differently on the two bodies, the difference is in
one of the two adapters and **not** in the ability. Read them side by side.

- **Only the state authority simulates, which is the `NetHealth` bargain.**
  The loadout's state — which slots are running, what is left on each, what
  is in the pool — lives in plain fields that know nothing about rollback,
  and Fusion re-runs past ticks on whoever predicts. A client predicting its
  own casts would re-spend essence on every re-simulation and never put it
  back. The host never re-simulates, so running it only there is correct
  with no rollback support at all. The cost is a round trip before your own
  teleport moves you — the position itself is the KCC's, which *is*
  reconciled, so the body arrives smoothly, just late. Predicting the cast
  locally needs the loadout's state `[Networked]` and rollback-aware, which
  is a real job and should be done on purpose.
- **But a client must apply the passives anyway, and that took a second
  pass to see.** Wired Reflexes gives 1.15x speed while merely carried, and
  movement *is* predicted — so if only the host applied it, the two would
  disagree about where the body is on every tick for as long as it was
  carried. `AbilityLoadout.ApplyScales` re-applies the passives and nothing
  else. It is safe precisely because **passives are re-applied, never
  remembered**: `WhileAssigned` is a function of what is in the slots, which
  is on the prefab and identical everywhere, and `Sustain` of which slots are
  running, which a client is told. An ability whose `WhileAssigned` touched
  the world rather than scaling a value would break this.
- **Two values travel and no more**: `Available`, and a bitmask of which
  slots are running. What is locked, what is invested and how fast the pool
  refills are all functions of that mask plus what is in the slots, so a
  client **works them out** rather than being told — three floats a tick off
  the wire for no loss. Per-slot countdowns are not sent at all, because
  nothing draws them: a tile says running or not, not how many seconds.
- **`NetPlayer` calls the loadout from inside its own tick** rather than
  letting it have a `FixedUpdateNetwork`. A passive that scales speed has to
  scale the speed *that* tick uses; applied after the move it lands a tick
  late, and on the tick a surge ends it does not land at all. The order two
  `NetworkBehaviour` callbacks run in is a property of component order rather
  than of anything written down, so **the one that owns the move owns the
  order**.
- **The ability speed and jump scales are plain fields, not `[Networked]`.**
  They are rebuilt from scratch every tick by whatever is assigned, so they
  are derived state and a re-run of the same tick produces the same pair —
  the same rule the round clock and the shot trajectories follow.
- **`IsCrouched` is the crouch button, not a stance**, because this body has
  no stances. Read off the tick's input rather than kept as state, so a
  re-run answers the same. Both answers come back narrower here than in
  `TestArena` — no prone, no cover — and no ability has to know that.
- **`NetPlayerHud` binds to whichever body is local.** The widgets are the
  real `EssenceMeter` and `AbilitySlotTile` with one `Bind` method each, so
  the pips, the two price rows and the "cannot afford that" colour come
  across rather than being approximated. It builds itself because these
  bodies come out of `NetworkRunner.Spawn` and a scene object cannot hold a
  reference to one — the same reason `NetMarker` finds the splat pool itself.
  It builds in **`Start`, not `Awake`**: `AbilitySlotTile` reads
  `TouchControls` in its own `Awake`, and the controls do not exist until
  `NetTouchHud`'s `Awake` has run, in an order Unity does not define.
- **On touch the tile is the button, and the press goes on the wire as a
  button.** `AbilitySlotTile.OnPointerDown` latches into `AbilityLoadout`,
  which is right in `TestArena` and does nothing here — the networked
  loadout is driven from the tick and its `FixedUpdate` never runs. So each
  tile also carries a `TouchHoldButton` that `NetInputCollector` reads into
  `Ability1..4`, like every other on-screen button. It carries no `tint`, so
  it is pure input and does not fight the tile for the colour.
  `RequestActivate` now **refuses on a disabled loadout** rather than
  latching a press nobody will ever read.
- **Still missing over there, and all of it `TestArena`'s:** stances, cover,
  the state machine, rounds, bots, teams. A teleport downward has nowhere to
  go in a single-storey arena, and this said "so crouch-casting it refuses
  and refunds, correctly" for three weeks. It was not correct: a cast that
  takes nothing and does nothing is indistinguishable from a broken button,
  which is exactly how Chris reported it on 2026-12-29. It falls back to the
  movement direction now. Respawning arrived with protocol 9.

**What is still outstanding from PR 2's movement spike:**

- **Jump's coyote and buffer windows are measured in `Time.time` in
  `TestArena` and cannot stay that way.** They have to be counted in ticks
  from `[Networked]` state. PR 2's jump is a bare `IsGrounded` test with
  neither window, so this is a thing the merge *loses* and has to put back —
  the windows are there because `isGrounded` flickers on ramps, and that does
  not stop being true over a network. **This is the same networked fall state
  that fall damage needs, so the two are one job.**
- Stances, cover and the whole `PlayerStateMachine` are absent from
  `NetworkArena` entirely.

**The `NetButton` trap, and how it was taken.** The enum had a single
`Ability` at bit 3, and its own comment says values are bit positions so new
ones must be *appended* — renumbering breaks clients on an older build. The
loadout needs four. Bit 3 is now **slot 1** and the other three were appended
at 4, 5 and 6 rather than the set being tidied up from zero: renaming a bit
is free, renumbering one is not. Nothing consumed bit 3 before this, so even
the rename cost nothing.

**Teleport** is 8 m in the direction you are *moving* (the tick's input, not
the camera, and not a measured velocity — two machines must agree), through
anything in the way. Only the destination is tested, never the route: going
through walls is the point. Casting while crouched goes **down**, and while
airborne goes **up blended with the way you are pressing** — straight up if
you press nothing, 45° if you hold a direction fully. That is what makes it
level traversal rather than a dodge and still leaves it something to aim:
the test building's floors are 4 m apart, so a standing jump-blink is still
exactly two of them. If the full distance lands inside something it tries
shorter hops and takes the longest that fits, refusing below 2 m.

It calls `PlayerMovement.CancelFall()` on arrival, so a teleport is also a
way to survive a drop, and then **leaves the body travelling along the
blink's direction at `exitSpeed`** rather than stopped dead. A forward
jump-blink therefore covers about 9.4 m of ground where it used to cover
none. The exit never points downward, and the reason that is decided in the
ability rather than in an adapter is worth reading before touching it — see
the protocol 12 entry.

Abilities are refused in cover and on the way to it, because those states
drive the body's position themselves and would fight anything that moves it.

**Passives are re-applied, never remembered.** `WhileAssigned` runs every
tick for every assigned slot. Before it does, the tick resets everything
abilities can scale back to neutral — `PlayerMovement.ResetAbilityScales()`
— and each ability scales it back in. So nothing can get stuck on, two
abilities stack by multiplying, and unassigning one simply stops it with no
enter/exit bookkeeping to go wrong. Abilities get their **own** multiplier
channel: sprint belongs to `RunningToCoverState` and stance to
`PlayerStance`, and all three apply at once, so a shared field would mean
whichever wrote last won.

**Two abilities exist.** `TeleportAbility` is magic: 20 a cast, reserves
nothing. `WiredReflexesAbility` is tech: free in essence to use, and **locks
25 while merely assigned**. Carrying it therefore drops the usable pool from
100 to 75 and Teleport from five casts to three, which is the trade the whole
model exists for.

**The surge is paid for in health**, 15 the moment it starts, and it runs 5
seconds and ends itself. Three sources, and they only agree once you read
all three:

- the manual: "this surge of electrical activity overloads reflex pathways
  and causes muscle necrosis, **injuring and potentially even killing** the
  user."
- the wiki: "Activating Wired Reflexes enhances all these effects, but
  **deals damage somewhat less than a single pistol shot** would inflict."
- IGN: "allows you to **sacrifice some health for a short burst** of speed."

**One payment, on activation, for one burst** — not a drain per second. I
built the drain first from the manual alone, reading "this surge ...
overloads" as an ongoing state; the other two are explicit that it is a
single cost, and "somewhat less than a single pistol shot" is a *number*.
The marker does 20, so this is 15. **It can kill you**, with no floor and no
refusal, and a flat cost gets that for free — it needs no drain, only the
absence of a safety check.

**That is where `AbilityData.Duration` came from.** A one-off payment for an
effect lasting until you switch it off is a permanent boost for 15 health,
which is not a trade. The general rule, and the reason it is on the base
class rather than on this ability: anything charged once up front needs a
duration, anything charged per second limits itself and does not. The
loadout counts it down from the tick's delta into a per-body array, so a
toggle and a burst share one mechanism and 0 means "no duration" rather than
"expired". **The 5 seconds is the one number here nobody has sourced** — the
cost is the wiki's, the lethality is the manual's, the duration is a guess
on the asset to be tuned.

It hurts **only while activated**, because the implant itself is "a
relatively painless procedure ... as long as the tech is assigned". It used
to invest 20 essence while surged; that was a placeholder standing in for
the health cost while `Health` was a hit counter, no source mentions a surge
costing essence, and it is gone. Nothing now exercises `EssenceInvested`,
which is fine: the loadout's "an investment has to be affordable" check
still stands and the magic that reserves while active — Tree of Life,
Strangle, Summon — is what it was written for.

**What a tech locks should vary by type, and does not yet.** A tech-stats
table Chris found on 2026-12-06 puts Wired Reflexes at 2 essence blocked for
a Troll, 3 for a Dwarf and 4 for an Elf — the more magical the body, the
more cyberware costs it, which is the tabletop rule and exactly the kind of
trade-off the four types are for. Our pool is ten pips of ten, so that is
20/30/40 and the flat 25 sits between the first two. This belongs on
`MetatypeData`. **Treat those numbers as reported, not verified**: that
table is an AI summary and its own footnote admits a price discrepancy with
the in-game buy menu. The manual, wiki and IGN quotes above are direct and
are what the build rests on.

Still missing from it: faster reload, which needs a magazine model, and the
katana deflect, which needs a katana. Neither is on the HUD either —
`AbilitySlotTile` draws prices in essence pips and has no way to say "and
fifteen health", so the tile reads as free to use, which is true and
incomplete.

**An investment has to be affordable.** Reserving essence means holding it,
so a sustained ability needs its cost *and* its investment in hand before
it will start. Without that check it would start on an empty pool and the
reserve would eat the ceiling out from under whatever was left.

**On the HUD.** `EssenceMeter` (top-left) draws the pool as a column of
pips, the leading one part-lit so smooth regeneration still reads, with
reserved pips in a different hue at the **top** — so assigning an ability
visibly takes the top off the pool rather than eating into what you have.

`AbilitySlotTile` draws each slot with **two price rows in the same pip
unit**, taken from the meter so the two cannot drift apart: gold for what a
use costs, pale for what the ability holds while carried or running. That
split is not a HUD invention — it is the shape of `AbilityData`, and the
source's own buy menu shows both numbers for every ability. A tile with no
gold pips and two pale ones is free to use and costs a fifth of your pool
just to carry, which is Wired Reflexes exactly.

On touch **the tile is the button**. The tiles are deliberately **not** in
`TouchControls`' list, which is the one exception to the rule that every
on-screen control lives there: the stick and the buttons are controls and
nothing else, so desktop deactivates them, but a slot tile is a readout on
every device and only its raycasting follows the input model.

**The HUD draws text now.** TextMesh Pro ships inside the ugui package but
its font assets were not in `Assets/`, so until 2026-12-06 state was colour
alone and key numbers were rows of dots. The essential resources are
extracted and committed under `Assets/TextMesh Pro`, LiberationSans SDF and
all, so nothing has to be imported by hand on a fresh clone. Two labels
hang off each tile: the ability's **name**, right-aligned to the left of the
tile and tinted with it, and the **key** as a digit in the corner. The
builder's `Label` helper makes them; it never positions them, because every
caller wants a different corner.

The key digit is hidden on touch, by `AbilitySlotTile` itself. There is no
2 key on a phone, where the tile is the button, so the number would name a
control the player has not got. Label text is written only when the slot
changes, never per frame, because setting text rebuilds the mesh — and no
label is ever a raycast target, since an ability name is a wide invisible
rectangle lying across the touch look area.

Palette and layout follow the source's *grammar* — bracketed tiles, pips,
an accent on dark panels — at Chris's request. All the colours are
serialised fields, so the palette is a knob. `Assets/hud-reference.md` and
`Assets/buy-menu-reference.md` cover where elements belong, what the source
showed, and which parts of its look must stay out.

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
- **A weapons room with a standing dummy — built 2026-12-13.** West of the
  field, through the opened west wall. See "The range room" above for what is
  in it. The design worry recorded here before it was built — that a dummy on
  the enemy team would take the round out of free roam — turned out to need no
  new flag and no second scene: `TeamId.None` already means hostile to
  everyone and in nobody's roster, which is a dummy exactly.

Hit registration is not a worry: Chris has tested it and it behaves.


## Parked ideas (deliberately not now)

Things Chris has decided he wants, recorded here so they are not lost, and
deliberately **not** being built yet. Do not start one of these because it
appears here; wait until he asks. The order of work he set out is magic and
weapons first, then the level, and only then details like these.

- **Join as a spectator until the round ends. Parked 2026-12-29.** Online,
  with bots filling the teams, a player who joins mid-round spectates and
  enters at the next round rather than appearing in a fight already under
  way. This is the elimination format's problem: rounds have no respawn, so
  dropping a live body into one hands a team a player the other side has
  already spent a life beating.
  The pieces already exist and should be reused rather than reinvented:
  `Combatant.Spectating` already keeps a body out of the roster, out of the
  hitbox set and out of the win check, and `RoundManager` reads the roster
  fresh each round, so a spectator who is cleared at a round boundary is
  simply in the next one. Over the wire the open questions are where the flag
  lives (`[Networked]` on the player, set by the host on join) and what a
  spectator's camera does, since `NetworkArena` has no spectator view.
  Related: this is also the natural moment to decide what happens to the bot
  whose place the joining player takes.

- **A control layout editor, rather than one perfect layout. Parked
  2026-12-29.** Let the player place and size their own on-screen controls.
  Chris's reasoning, which is the right way round: big studios ship a layout
  editor because **building a designer is easier than designing one layout
  that suits every phone size, hand size and grip**, and we already have the
  evidence — the current positions each needed a paragraph of justification
  (the stick plants itself wherever the thumb lands, so crouch had to move to
  the left edge at mid height to stop it stealing presses; jump went above
  fire rather than opposite crouch).
  `TouchControls` is already most of the way there by accident: it holds its
  controls as a **list** rather than being their parent, precisely because
  canvas sibling order is load-bearing, so each one can be moved
  independently without disturbing raycast priority. What is missing is
  persistence (`PlayerPrefs` or a profile asset), a drag-to-place mode, and a
  reset. The thing to be careful of is that order: a layout editor must not
  let a control be dragged over the cover markers in a way that steals their
  taps.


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
4. **GUIDs / missing scripts — and `.meta` files are easy to forget.** If
   prefabs show "Missing (Mono Script)", something regenerated them;
   `Editor/SceneValidator.cs` and `Editor/SceneDiagnostics.cs` help.
   **A missing or malformed `.meta` is invisible on the machine that made
   it** and only breaks on a clone, because `Library/` remembers the mapping
   locally. This has bitten the project three times, so check it rather than
   trusting it. Two sweeps, both cheap:
   - every tracked `.cs` has its `.cs.meta` tracked too —
     `for f in $(git ls-files '*.cs'); do git ls-files --error-unmatch "$f.meta" >/dev/null 2>&1 || echo "$f"; done`
   - every `.meta` under `Assets/` really starts `fileFormatVersion: 2` and
     carries a 32-hex `guid:` line. `PlayerControls.inputactions.meta` was
     20 lines of asset YAML with no guid at all from the first input commit
     until 2026-12-29, which meant a fresh clone generated a new GUID and
     **every input action reference in both scenes and the Player prefab
     resolved to null** — no move, look, fire, crouch, cover, jump or
     teleport. Hand-written metas must keep the GUID anything already
     references; never let a repair invent a new one.
5. **Pink materials** mean a render pipeline mismatch. The project is built-in
   RP; the builder uses `Standard` unless a URP asset is active.
6. **Input**: UI needs `InputSystemUIInputModule`. Old Input Manager calls
   (`Input.GetKey`) throw with `activeInputHandler: 1`.
7. **Fusion: the API names are settled, the behaviour is not.** As of
   2026-12-07 the SDK is imported and both assemblies compile clean, so
   `INetworkRunnerCallbacks` members, `StartGameArgs` fields,
   `SceneRef.FromIndex`, `NetworkButtons.WasPressed` and Simple KCC's
   `SetGravity` / `AddLookRotation` / `Move(velocity, jump)` /
   `GetLookRotation(bool, bool)` / `SetPosition` / `SetLookRotation` /
   `TransformRotation` / `IsGrounded` all exist with the signatures
   `NetPlayer` and `NetLauncher` use. One was wrong and is fixed: see the
   current-state section.
   **And it behaves.** Two peers connected, spawned and saw each other on
   2026-12-07, so the host/client flow, the input packing and the KCC move
   are all proven at runtime and not only at compile time. What is left is
   not the spike but everything it does not cover: `NetPlayer` has movement,
   look, jump and a crouch *speed*, and nothing else. No stances, no cover,
   no state machine, no shooting, no health, no rounds, no bots, no
   abilities. PR 2 was a movement spike and it is still exactly that.
   Simple KCC is a minor version behind the SDK — it reports last being
   tested against Fusion 2.1.1, and this is 2.1.4 build 2500. That has caused
   no trouble so far and is simply the first thing to suspect if the KCC
   misbehaves rather than the networking.
   Escape hatch if the Fusion code ever stops compiling again: remove the
   `UNITYPB_FUSION` define in Player settings, or move `Assets/Photon` aside,
   get back to a clean compile, then fix the networking errors one at a time.
   `Editor/FusionDefineToggle.cs` is what adds and removes the define.

   **Two things to do to `NetLauncher`. One is done, one is deliberately
   not.** `Core/NetVersion.cs` was on `main` before the networking was, so
   the protocol version existed before there was anything to version:

   - **Done on merge, 2026-12-06.** `StartGameArgs.SessionName` is now
     `NetVersion.Session(sessionName)`, so `unitypb-dev#p1` and
     `unitypb-dev#p2` are different rooms and an old build cannot find a new
     one. **This was the guard that mattered** and it went in first precisely
     because it needs no Photon API and therefore could not be got wrong. The
     protocol is on the status line too, because a mismatch has no other
     symptom: two builds simply never see each other, which reads as a broken
     connection rather than as different builds.
   - **Still to do: Photon's own app version**, which segregates the
     matchmaking lobby rather than only the room. Left unwritten on purpose
     and it stays that way until the SDK is imported — the call would
     otherwise be from memory, which is the whole subject of this item.

   And bump `NetVersion.Protocol` whenever the wire or the simulation changes
   — the rules are listed in that file. Bumping during development costs
   nothing because everyone rebuilds; forgetting costs a day of chasing a
   desync that looks like a gameplay bug, since a mismatched bit field errors
   on neither machine.
8. **Enums are append-only, and this bites before any networking.** Unity
   serialises an enum field as its **integer**, not its name, so every
   committed asset holds a position rather than a meaning:
   `GameCatalogue.asset` has `glyph: 13` and `tab: 0`, the ability assets have
   `kind: 0` and `kind: 1`, and the body prefabs have `zone: 3`. Insert a value
   in the middle of `GlyphShape`, `AbilityKind`, `CatalogueTab`, `BuildStatus`
   or `HitZone` and every one of those silently points at the wrong thing —
   silently, because the file still parses and Unity has nothing to warn about.
   So: **add new values at the end**, never reorder, and if something really
   must be renumbered, rebuild the generated assets afterwards and check them.
   This is the same rule PR 2's `NetButton` needs for the wire format (risk 7),
   for the same underlying reason, and the local version is the one that can
   bite today.
9. **A collider you did not create is still a collider in the way, and
   nothing on the prefab shows it.** `SimpleKCC` builds its own capsule at
   runtime, as a child called `KCCCollider`, on whatever layer
   `_settings.ColliderLayer` names — default 0, Default, which is in the
   weapon's `hitLayers`. The result was that **every shot in `NetworkArena`
   stopped on the body capsule and never reached a hitbox**, for three
   rounds of debugging, while looking exactly like working: the splat is
   parented to whatever was struck, so paint landed on the torso and no
   damage was ever applied. The whole fault reads as the netcode losing
   hits, which is where the time went.
   So: when anything can be shot, walked into or cast against, **list its
   colliders at runtime and check their layers** rather than reading the
   prefab. `NetMarker.CheckCollidersOnce` does exactly that on the first
   `Render` and logs an error, which is the cheap permanent version of this
   warning. And when a cast "hits but does nothing", **ask what it hit**
   before asking anything else — `NetTestHud`'s `last` line is there for it.
10. **A shader keyword only set from code does not survive a build.** Unity
   strips the variants no asset uses, so `EnableKeyword` works in the editor
   and silently does nothing in a build. `HitboxView`'s zones were
   see-through in the editor and solid in a build, hiding the body inside
   them. Keep a committed material with the keyword on and copy it;
   `Resources/HitZoneView.mat` is that for the zones. Verified 2026-12-29:
   **not one** of this project's materials uses a transparent Standard
   variant, so there was nothing to keep it in. It is editor-versus-build,
   not phone-versus-PC — the PC development build showed the same solid
   zones, which is what the cause predicts. The same trap caught the ability
   effects' material, which is why `EffectAssets` generates an asset rather
   than calling `Shader.Find` at runtime.
11. **A material a builder generates is not a material a clone has.** Twice
   now a prefab has been committed pointing at a `.mat` that was never added
   to git — `NetJoint.mat`, referenced six times by `NetPlayer.prefab`, and
   `AbilityEffect.mat`. It is invisible locally, because the file is sitting
   right there in the working copy. After a change that makes a builder
   create an asset, run `git status` and look for an untracked one.

## When you bump the protocol

Update [docs/network-layers.md](docs/network-layers.md) in the same commit.
It is the index of what is on the wire — every `[Networked]` property, every
`NetInput` field, every `NetButton` bit, plus the protocol history — and an
index that has drifted is worse than none, because it is believed.

## House rules

Work in small commits. Explain each fix in plain language. Do not change the
design decisions below without asking Chris.

## Design decisions (from Chris)

- **Netcode: Photon Fusion 2, decided.** Host mode while developing, dedicated
  server later. Internet Quick Play/matchmaking, not LAN-by-IP. Paid tiers OK
  if it grows.
- **Protocol version: `Core/NetVersion.cs`, now `Protocol = 6`.** Set to 1 on
  2026-12-06; 2 when shooting went on the wire, 3 when the aim did, 4 when
  `NetMarker` grew its shot counters and 5 when the trigger stopped doubling
  the first shot of a burst, all four on 2026-12-07; 6 when the abilities
  went over on 2026-12-13. The 5 changed no wire layout at all and still
  needed a bump: the shooter predicts its own fire, so a peer on 4 would
  predict a second shot the host never took.
  Chris asked for it up front so it would not be forgotten at merge time. It
  guards against mismatched builds misreading each other's packed input,
  which errors on neither machine and so reads as a gameplay bug. Bump it for
  any change to the wire or to simulation both sides must agree on; the rules
  are in the file and the two merge steps are in known risk 7.
- Netcode rules for ported systems: simulate in `FixedUpdateNetwork` from tick
  input and `[Networked]` state; no `Update`/`Time.deltaTime`/
  `UnityEngine.Random`/coroutine timers in gameplay sim. Hotspots to migrate:
  deltaTime movement, coroutine round timers, static `EventBus`
  with GameObject refs, NavMesh run-to-cover state.
- **`TestArena` stays un-networked, on purpose. Chris, 2026-12-07.** It is
  where a mechanic gets proved before it is asked to survive a wire: get the
  movement and the action right there, then upgrade it to netcode. So a
  gameplay component must keep working with no runner in the scene, which
  rules out simply making it a `NetworkBehaviour`.
  **The standing obligation that comes with it**: watch for netcode
  restrictions while building in the simple arena, because the cost of
  ignoring them is paid at port time. The rules above are the list — no
  `Time.deltaTime`, no `UnityEngine.Random`, no coroutine timers in anything
  that will be simulated.
  The shape this produces is the one `AbilityLoadout` already uses, and it is
  worth copying rather than re-inventing per system: **a pure core that takes
  its input and its delta as arguments, with a thin adapter on each side** —
  `FixedUpdate` in `TestArena`, `FixedUpdateNetwork` under Fusion.
- **Shooting is data-driven projectiles, not an object per shot. Chris,
  2026-12-07; the un-networked half built the same day.** Paintballs live in
  a `[Networked]` buffer on the shooter, are simulated in
  `FixedUpdateNetwork`, and are drawn locally from the pool that already
  exists. The alternatives were weighed and rejected: a `NetworkObject` per
  paintball is the quickest to get working and a known scaling trap, with
  the marker automatic and mobile a target; lag-compensated hitscan is
  cheapest but throws away travel time and the arc, which is a
  weapon-design change rather than a port. Range falloff survives all three,
  so it was not the deciding factor. See the shooting section for what is
  built.
- **100 HP** with per-weapon damage, replacing hit-count health. **Built
  2026-12-06**; the damage section below has the shape of it. Possibly a
  slower pace for mobile.
- **No passive HP regen.** Healing comes from abilities, map pickups/health
  stations, teammates. Draft also has Downed/revive (bleed-out ~20 s, 3 s hold
  to revive).
- **Round-based elimination first.**
- **Magic and tech pay in essence, and there are no cooldowns. Decided
  2026-12-06, against the manual.** One pool per body with three bands, as
  the original HUD showed them: available, depleted (spent, regenerating),
  and reserved. Magic spends on each use and some magic reserves more while
  active; tech costs nothing to use but reserves essence for as long as it
  is merely *assigned*. Cost against regen is the entire limiter. **Do not
  add a cooldown** — the point is that a frail high-essence type can cast
  back to back and a tanky one cannot, and a timer hands every type the
  same rhythm. If something needs holding back, change its cost or the
  caster's regen. Ability data is ScriptableObjects; the slot count is the
  length of the loadout array, not a constant (the manual gives three, this
  design says four).
- **4 original races with trade-offs**: frail/high-magic; balanced with more
  money; tanky, low-magic, shield; magic-drain with fast regen. Draft names
  (original): Veilborn, Freeholder, Bulwark, Lodestone.
- **Buy system undecided.** Chris likes a round-buy idea (Perfect Dark Zero
  style) but is wary of balancing guns plus powers. Don't build one without
  asking. The **catalogue menu** (Tab) now shows everything that would be on
  sale and sells none of it, on purpose — see the section above. Money, the
  buy window, earning and carry-over are all still open.
- **Placeholder names in the catalogue menu, decided 2026-12-06.** The menu
  shows the source's own ability and weapon names, because without icons an
  original name nobody has seen before tells you nothing. Chris made this
  call after I argued against it; the argument and the carve-out are in the
  Goal section, and the originals to swap in are in each entry's
  `proposedName`. **These have to be replaced before anything ships.** My
  objection, for the record, was not that the individual words are risky —
  most of them are ordinary English — but that the same twelve names in the
  same two categories in the same menu is recognisable as a set, and that
  placeholder names grow roots: `CLAUDE.md` already documents what happened
  with the paintball vocabulary, where GUIDs and serialised field names now
  hang off it. Keeping them out of filenames and class names is what stops
  that happening here.
- **Feature gap list: `docs/feature-gap.md`.** What Shadowrun (2007) let players
  do that this game cannot yet, per-system, plus proposed mechanics for the four
  types and a suggested build order. Chris chose Human / Dwarf / Elf / Troll as
  the type names, which supersedes the original draft names below; the four
  archetypes are unchanged and the mapping is in that doc.
- The combat design doc (HP, downed/revive, abilities) is a Claude Doc outside
  the repo: https://claude.ai/artifact/UY7J2KkVDksgBCgwzgRUC1 (draft, not
  final). It is not in the repo.
