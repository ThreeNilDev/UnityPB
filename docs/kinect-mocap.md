# Your own motion capture with a Kinect

How to record animation with your Kinect, clean it up in Blender and play it
in this game. The aim is a feel that is your own rather than the same Mixamo
moves every other indie shooter uses.

This was written without a Kinect to test against. The software names and
requirements come from each tool's own documentation (links at the bottom)
and should be checked against the current versions before you buy anything.

## What to capture, and what not to

**Capture the upper-body moves that give a character its personality. Keep
Mixamo for walking and running.**

A depth camera is good at arms, torso and head when the actor faces it. It is
weak at the things that make locomotion convincing: feet touching the floor
(it is noisy about where the floor is, so feet slide and float), turning
(with one sensor, the far arm and leg disappear behind the body), and lying
down (prone is mostly hidden from a front-facing camera). Cleaning up a walk
cycle by hand takes much longer than downloading one.

That fits this game well, because what should feel unique is the **casting**.
Good first captures, in the order they pay off:

1. **Cast gestures**: `Gesture_Magic` and `Gesture_Tech`. These are short,
   about a second, upper body only, and the controller's gesture layer
   already masks the legs out, so leg noise does not matter at all. Later one
   per ability, and per character type, is where the four types get
   different body language.
2. **Idles**: `Stand_Idle`, `Crouch_Idle`. Small breathing and weight shifts.
   Feet barely move, so there is little to clean up.
3. **Emotes, taunts, a revive gesture, a downed pose.** None of these have
   slots yet. Add them when the systems exist.

Leave the walk, run, crawl and jump slots on Mixamo, at least until the rest
looks right.

## Which sensor

You have two Kinects, probably a first-generation one (Xbox 360 / Kinect for
Windows v1) and a second-generation one (Xbox One / Kinect for Windows v2).
**Use the v2.** It tracks 25 joints to the v1's 20, has a much better depth
camera, and the free tools below are written for it.

To run a v2 on a PC you need:

- Windows 10 or 11 (8.1 minimum).
- A **USB 3.0** port. The v2 is fussy about the USB controller, and Intel or
  Renesas controllers are the safe choice.
- If it is the Xbox One sensor, the **Kinect Adapter for Windows**, which
  supplies power and USB. They are discontinued and sold second-hand.
- The **Kinect for Windows SDK 2.0** from Microsoft, which includes the
  driver and Kinect Studio. Kinect Studio's body viewer is the first check
  that the sensor works.

**Two sensors.** Two angles fix the occlusion problem, because one camera
sees the arm the other loses. But the v2 SDK supports **one sensor per PC**,
so two v2s mean two PCs, or a third-party driver. Mixing a v1 and a v2 in one
capture is not something any of these tools documents, so don't plan on it.
Start with one v2. Add a second only if occlusion turns out to be what is
ruining your takes.

## Capture software

| Tool | Sensors | Exports | Cost | When |
| --- | --- | --- | --- | --- |
| **Kinect Animation Studio** | one v2 | FBX | Free, open source (MIT) | Start here. Records the SDK's skeleton straight to FBX. |
| **Brekel Body v2** | one v2 | FBX, BVH | Check current licence | Better filtering and a cleaner skeleton than the raw SDK. A long-standing choice for Kinect-to-game work. |
| **iPi Recorder + iPi Mocap Studio** | 1–4 depth sensors | FBX, BVH | Recorder free; Studio paid, 30-day trial | The multi-sensor route. Records on one or more PCs, then solves the take offline. Needs a 2.5 × 2.5 m clear space for the recorder and tracks in about a 2 × 2 m area. |

Try the free single-sensor route first. Paying for iPi only makes sense once
you know the moves you want and that one camera can't capture them.

## Recording

- **Start every take in a T-pose**: arms straight out, palms down, feet
  under the hips, facing the sensor. Hold it for a second. Retargeting and
  cleanup both use it as the reference.
- **Stand 2 to 3 m from the sensor**, whole body in frame, with a clear
  floor. Wear fitted clothes. Avoid black, shiny and very loose fabric, which
  the depth camera reads badly.
- **Face the sensor** for anything that matters. A side-on cast loses the
  far arm.
- **Short takes, one move each.** Three tries of one cast beats one long
  take of ten casts.
- **Loops start and end in the same pose.** For an idle, drift and come back.
- **Raise your right hand on the first take of every session**, then check
  in Unity that the mannequin raises its right hand too. Depth-camera tools
  disagree about mirroring, and a mirrored set is much easier to catch on
  day one.
- **Exaggerate.** Game animation reads at 20 m on a small screen, and a
  natural movement looks like nothing at that size.

## Cleanup in Blender

Import the FBX (File > Import > FBX) or BVH. Then, per clip:

1. **Scale and facing.** The armature should be about 1.8 m tall, facing −Y
   in Blender, which becomes +Z forward in Unity. Kinect skeletons often
   arrive facing the camera, so rotate 180° about Z if needed. Apply
   rotation and scale on the armature (Ctrl+A).
2. **Trim.** Keep the T-pose as frame 0 and cut everything before and after
   the move.
3. **Smooth the jitter.** Graph Editor, select the bone rotation curves,
   then Key > Smooth, using the Gaussian or Butterworth smooth. Do the hands,
   forearms and head first, since that is where the noise shows. Smooth
   lightly, because too much turns a sharp cast into slow motion.
4. **Fix the feet**, for idles only. Pin them with an IK constraint, or flatten
   the foot bone's location curves so they stop sliding. The gesture layer
   ignores the legs, so gestures do not need this.
5. **Make loops loop.** Copy the first keyframe to the last. A Cycles
   modifier on the curves lets you check the seam.
6. **Export:** File > Export > FBX. Choose Armature only (and the mesh if
   there is one), Bake Animation on, Add Leaf Bones off, Forward **−Z**,
   Up **Y**, Apply Scalings **FBX Units Scale**. One action per file keeps the
   Unity side simple.

## Into Unity

Same as a Mixamo clip, with one extra step:

1. Rig tab: **Humanoid**, **Create From This Model**, then **Configure…**
   Unity auto-maps most naming conventions, but Kinect skeletons use their
   own. If anything is red or unmapped, map it by hand. Kinect v2 joint names
   correspond like this, though the exact names depend on the export tool:

   | Unity humanoid | Kinect v2 joint |
   | --- | --- |
   | Hips | SpineBase |
   | Spine | SpineMid |
   | Chest | SpineShoulder |
   | Neck / Head | Neck / Head |
   | Left Upper Arm / Lower Arm / Hand | ShoulderLeft / ElbowLeft / WristLeft |
   | Left Upper Leg / Lower Leg / Foot / Toes | HipLeft / KneeLeft / AnkleLeft / FootLeft |

   Right side likewise. In Configure, use **Pose > Enforce T-Pose** if the
   rest pose is not a clean T. Apply.
2. Animation tab: Loop Time for loops, and Root Transform Rotation, Y and XZ
   all set to **Bake Into Pose**.
3. Drag the clip into its slot on
   `Assets/_Project/Animation/CharacterClips.overrideController`.

A gesture clip only needs to be good from the waist up, since the gesture
layer's mask throws the legs away. A Kinect cast can go straight in next to
Mixamo locomotion with no leg cleanup at all, which is why it is the best
place to start.

## Where this goes next

- **One gesture per ability.** The controller has two gesture slots, magic
  and tech. Once there are more abilities and their casts are captured, the
  gesture layer grows a state per ability, keyed by slot or by an id on
  `AbilityData`. That is a small change to `CharacterBuilder` and
  `CharacterAnimator`.
- **One gesture set per character type.** The four types are meant to
  differ in build and in how they handle magic. Body language is a cheap way
  to show that difference once the types exist. That would mean an override
  controller per type, all sharing the one state machine.

## Sources

- iPi Soft, [multiple depth sensors user guide](https://docs.ipisoft.com/User_Guide_for_Multiple_Depth_Sensors_Configuration): one v2 per PC with the Microsoft SDK, USB 3.0, capture area, recorder free
- iPi Soft, [distributed recording](https://docs.ipisoft.com/Distributed_Recording)
- [Kinect Animation Studio](https://marcojrfurtado.github.io/KinectAnimationStudio): Kinect v2 to FBX, MIT licence
- Brekel, [Kinect 2 to Unity workflow thread](https://groups.google.com/g/brekel-kinect/c/FWjZDZhszdY) and [Brekel Body 2 to Unreal retarget write-up](https://forums.unrealengine.com/t/success-kinect-2-mocap-brekel-body-2-and-3-import-fbx-retarget-to-unreal-mannequin/152946)
