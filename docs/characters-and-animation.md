# Characters, animation and per-part hitboxes

What the humanoid body is, how to see per-part damage working, and which
Mixamo clips to download so it animates properly. For recording your own
animation with a Kinect, see [kinect-mocap.md](kinect-mocap.md).

## What you get after a rebuild

Run **Tools > UnityPB > Rebuild Test Arena**. The prefabs committed before
this change are still the capsule bodies, and the builder only runs by itself
when the scene is missing, so you have to rebuild once.

Every body, the player's and the bots', is now a jointed **mannequin**: boxes
for the trunk, capsules for the limbs, a sphere for the head with a dark
visor so you can tell which way it faces. It has a real humanoid Avatar, so
Unity can play any humanoid clip on it: Mixamo, a Kinect capture or an Asset
Store pack.

It has **15 hitboxes**, each a child of its bone so it moves with the pose:

| Zone (multiplier) | Parts |
| --- | --- |
| Head (2x) | head |
| Torso (1x) | pelvis, belly, chest, neck |
| Arm (0.75x) | upper arm, forearm, hand, each side |
| Legs (0.85x) | thigh, shin, foot, each side |

A neck shot counts as torso. That is a rules call, and the smaller number is
the safer default. It is one line in `BoneHitboxFitter.Fit` if you want necks
to count as heads.

**Until you add clips, the mannequin is posed by code** (`PlaceholderPose`).
It walks, strafes, crouches, lies prone, tucks its legs when in the air,
holds its arms out front as if holding a gun, and throws its right arm up
when you cast. The movement is crude, but it matters for testing: the
hitboxes go where the limbs go, so crouching really does tuck the legs in,
and the arms in front cover some of the chest, as they would on a real model.
It switches itself off as soon as one real clip is assigned.

The local player's own mannequin only casts a shadow. Otherwise you would
see the inside of your own head and arms. Bots are fully visible.

**Tools > UnityPB > Humanoid Bodies** is a checked menu item, on by default.
Untick it and rebuild to get the old capsule back. If the new body
misbehaves, that switch gets you back to a working game.

## Testing damage per body part

This is the reason for the change. With **Spawn Bots** on, shoot one bot in
one place, then read its hp in the debug **Players** panel. One trigger pull
gives one number. With the marker's 20 damage, close up:

| Hit | Expected |
| --- | --- |
| Head | 40 |
| Chest / belly / pelvis / neck | 20 |
| Thigh / shin / foot | 17 |
| Upper arm / forearm / hand | 15 |

Before this change an **arm hit of 15 could not happen at all**, because the
capsule body had no arm hitbox. So a 15 shows that the arm hitboxes work,
just as a 40 shows the head does.

Damage drops with range, so stay within 25 m or the numbers above shrink.

To see the hitboxes, select a bot in the Hierarchy during Play and turn on
Gizmos. The `Hitbox …` children of each bone draw as green collider outlines.

## The animation setup

Everything is generated under `Assets/_Project/Animation/`:

- **`Character.controller`**: the state machine. It is rebuilt each time, so
  don't edit it by hand.
- **`CharacterClips.overrideController`**: **this is where your clips go.**
  It is created once and never overwritten, so a rebuild keeps every clip
  you assigned. Select it, and the inspector lists every slot with an empty
  box beside it. Drag a clip into the box.
- **`Slots/*.anim`**: one empty stand-in clip per slot. The override
  controller keys its slots by these, so don't delete or regenerate them,
  or every assignment is lost.
- **`UpperBody.mask`**: chest, arms and head, used by the gesture layer.

**Layer 1, Locomotion.** One state per stance, each a 2D blend on the body's
local velocity in m/s, plus an Air state blended on vertical speed:

| State | Slots | Blend positions |
| --- | --- | --- |
| Stand | Idle, Walk ×4 directions, Run ×4 directions | walk 2 m/s, run 5 m/s |
| Crouch | Idle, Walk ×4 | 3 m/s |
| Prone | Idle, Crawl forward and back | 1.5 m/s |
| Air | JumpUp (going up), Fall (coming down) | ±4 m/s |

Checked against the code on 2026-12-29, and the crouch row **was wrong over
the wire until protocol 10**. The blend positions come from `PlayerMovement`'s
5 m/s and `StanceSettings`: standing ×1 = 5, crouched ×0.6 = 3, prone ×0.3 =
1.5. But `NetPlayer` carried its own `crouchSpeedMultiplier` of **0.5**, so a
networked body crouch-walked at 2.5 m/s into a tree that tops out at 3 — it
would never have reached the full crouch clip, and the legs would have moved a
little slower than the body travelled. Foot sliding, online only, crouched
only, and invisible until there were crouch clips to slide.

Fixed at protocol 10 by making the two bodies agree rather than by moving the
blend position, since the same game should not crouch at two different speeds
depending on the scene. All five movement numbers now come from
`Core/MoveTuning.cs`, which exists so that this class of bug takes one edit
instead of an audit. **If you retune a speed, retune it there**, and check
these blend positions still match the product.

The stance comes from `PlayerStance`, and the transitions fire from Any
State, so crouching mid-stride cuts straight across. The ground check is
smoothed, because the raw one flickers on ramps and the legs would twitch
into the fall pose at every floor join.

**Layer 2, Gesture.** Upper body only, layered over locomotion, so your legs
keep moving while your arms cast. Normally it plays nothing. Each successful
ability cast plays `Gesture_Magic` or `Gesture_Tech`, depending on the
ability's kind. This is the best layer for **Kinect captures**, as the
Kinect doc explains.

**Parameters** (set by `CharacterAnimator`): `MoveX`, `MoveZ`, `Speed`,
`Stance`, `Airborne`, `VerticalSpeed`, `LookPitch`, `Gesture` (trigger),
`GestureKind`. No state uses `LookPitch`: aiming is not a layer of clips, it is
added in code, below.

**Aiming and leaning are added on top of the clips** by `BodyPosture`, in
`LateUpdate` after the Animator has posed the body. The spine, head and arms
follow the look up and down, and the whole body leans into starts, stops and
turns. So a clip set does **not** need aim-up and aim-down poses or baked-in
leaning: author the clips looking level, with the gun pointing straight ahead.
The amounts are under **Posture** on `CharacterAnimator`, and setting Aim
Amount or Lean Per Speed to 0 switches that half off.

## Which Mixamo clips to fetch

Mixamo's library changes and the names are not stable, so the table gives
**search terms**, not exact titles. A rifle set looks best, since every body
holds a gun. For every **locomotion** clip, tick **In Place** before
downloading. The controller does the moving, and root motion is off.

| Slot | Search Mixamo for | Notes |
| --- | --- | --- |
| Stand_Idle | rifle idle | |
| Stand_WalkForward / Back | rifle walk, walk backward | In Place |
| Stand_WalkLeft / Right | strafe walk left / right | In Place |
| Stand_RunForward / Back | rifle run, run backward | In Place |
| Stand_RunLeft / Right | strafe left / right (run) | In Place |
| Crouch_Idle | crouch idle (rifle) | |
| Crouch_WalkForward / Back / Left / Right | crouch walk, crouch strafe | In Place |
| Prone_Idle | prone idle | If there is no prone set, leave it and see below |
| Prone_CrawlForward / Back | crawl / prone forward | In Place |
| Air_JumpUp | jump up / rifle jump (the rising part) | Trim to the take-off |
| Air_Fall | falling idle | Loop |
| Gesture_Magic | spell cast / magic attack | Upper body only; legs are masked out |
| Gesture_Tech | button press / activate / taunt | Same. Good Kinect candidate |

**Start with eleven**, which is Stand and Air filled completely: all nine
Stand slots, plus Air_JumpUp and Air_Fall. Fewer is tempting and does not
work. Clips are all or nothing *per stance* (see importing, below), so a
partly filled Stand is reported INCOMPLETE and every slot left out plays
Unity default half-crouch with the arms out -- which offline the hitboxes
take too. Air is in the eleven because you cannot test standing movement
without jumping during it.

Leave Crouch, Prone and Gesture empty until you are ready to fill each one
completely. The placeholder is already off by then, so those stances will
look wrong in the meantime, and that is expected rather than a fault.

Mixamo download settings: **FBX for Unity**, **30 fps**, **Without Skin**
for animation-only files, keyframe reduction **none**. If the Format
dropdown offers only **FBX Binary(.fbx)**, take it -- the Unity variant is
only a pre-applied scale and rotation, and a Humanoid rig retargets through
the Avatar either way.

**Without Skin is the one to get right**, because it is the only setting
here that costs anything: every With Skin download bundles another copy of
the whole character mesh, so twenty-one of them is twenty-one meshes and
twenty-one material sets in the project for one body.

**Download the character itself once, With Skin, as the T-Pose animation.**
That is how a T-posed mesh comes out of Mixamo, and the hitbox fitter needs
one -- see using a real character model, below. Download every clip against
that same character so the proportions match.

## Importing a clip into Unity

For each downloaded FBX, in the inspector:

1. **Rig** tab: Animation Type **Humanoid**, Avatar Definition **Create From
   This Model**. Apply. Unity retargets from this Avatar to the mannequin's.
2. **Animation** tab: tick **Loop Time** for anything that loops (idles,
   walks, runs, crawl, fall). Under Root Transform, set Rotation and
   Position Y to **Bake Into Pose** and leave **Position XZ UNBAKED**. Use
   **Based Upon: Original** for rotation and **Feet** for Y. Apply.

   **The third one is deliberately the odd one out, and this page said the
   opposite until 2026-12-30.** Rotation and height are shapes of the pose:
   a prone body is lying down, a crouched one is held low, and baking is
   what keeps that shape while the root is left alone. Horizontal travel is
   not a shape, it is displacement, and displacement belongs to the
   controller. Baked, the travel stays in the bones while the GameObject
   stands still -- the mesh walks away from its own collider and snaps back
   at every loop, which reads as the body going through walls the player is
   standing against. Unbaked, the travel is extracted as root motion, Apply
   Root Motion is off on every body here, so it is discarded and the clip
   plays in place. `Tools > UnityPB > Fix Animation Import Settings` sets
   all three.
3. Drag the clip, which is the triangle-icon asset inside the FBX, into its
   slot on `CharacterClips.overrideController`.

Press Play. `CharacterAnimator` sees a real clip, switches the placeholder
off and turns the Animator on. The hitboxes now follow the clip's pose.

**Prone is the one to watch.** A prone clip has to lie the body flat through
its root rotation. If the body stays upright when prone, check that Root
Transform Rotation is set to Bake Into Pose and Based Upon Original. 

**Switching from the placeholder to clips is all or nothing.** Once any slot
has a clip, the Animator drives the whole body, and every slot still empty
plays Unity's default humanoid pose: a half-crouch with the arms out. The
hitboxes take that pose too. So fill a stance completely before you test it,
and expect prone to look wrong until it has prone clips.

## Checking what you have

**Tools > UnityPB > Check Animation Clips.**

Twenty-one slots and four settings per clip is eighty-four tick boxes, and
every one of them fails *silently* — a clip with the wrong rig simply does not
retarget, and one without its root baked walks the body off its own collider a
few centimetres at a time. Neither prints anything.

The checker lists every slot, what is in it, and what is wrong with it: rig
not Humanoid, Loop Time off where the slot loops, and each of the three Bake
Into Pose channels. It only reads — the fix for most of what it finds is a
tick box and a human deciding which clip belongs where.

Read the **stance summary** at the end first. Given that clips are all or
nothing, the useful question is never "how many clips do I have" but "which
stances are safe to test", which is what it answers.

## Using a real character model instead of the mannequin

When you want a proper mesh, such as a Mixamo character or later your own:

1. Import it as **Humanoid** (Rig tab, Create From This Model) and check that
   the Avatar configures without errors.
2. Put it in place of the `Model` object under the Player or Bot prefab. Give
   its Animator the override controller, set Apply Root Motion off and
   Culling Mode to **Always Animate**. The culling mode matters: an Animator
   that stops updating off-screen leaves the hitboxes frozen, and bots shoot
   each other off-screen.
3. Select it and run **Tools > UnityPB > Fit Hitboxes To Selected
   Character**. It finds bones by humanoid role, not by name, and works out
   each box's direction from where the bones actually are. So it fits any
   humanoid rig. The model must be in its T-pose when you run it.
4. Point `CharacterAnimator`'s **Animator** and **Model** fields at it, and
   the Combatant's **Hitbox Root** and **Visual** and the EliminationHandler's
   **Objects To Hide** at the new model root. Clear the **Placeholder**
   field, because the hand-posed fallback only understands the mannequin's
   own bones.

The builder does not do this yet, because there is no model to do it with.
When there is one, step 2 onwards belongs in `CharacterBuilder` so a rebuild
keeps it.

## What this means for the netcode

Animation is **presentation only**. `CharacterAnimator` reads movement,
stance, look and the loadout. Nothing reads anything back from it. Under
Fusion it moves to `Render()` and reads `[Networked]` state, and the
simulation does not change.

**Hitboxes are the exception, and they will need work then.** Over a
network, server-side hit checks have to rewind each body to where the
shooter saw it, which is lag compensation. Fusion has its own components for
that, a `HitboxRoot` on the body and a `Hitbox` per part. Ours would be
replaced or wrapped, and the pose they sit in would have to be the same on
every machine. The fitter is what makes that cheap: it already knows where
every part goes. Check Fusion's own docs for the exact API when the SDK is
in, as known risk 7 says.

The cast-gesture hook is already network-shaped. `AbilityLoadout.Activations`
is a counter that presentation watches for change, not an event. A
`[Networked]` counter gives a client that missed a tick the same signal.
