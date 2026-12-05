# UnityPB

Single-player paintball against bots: stances, cover, utility-AI bots and a round/match loop.

## Opening the project

1. Open this folder in Unity **6000.3.9f1** (Unity 6.3 LTS) from Unity Hub.
2. Let the packages resolve (Input System, AI Navigation, uGUI).
3. The first time the project opens without `Assets/_Project/Scenes/TestArena.unity`, the
   editor builds it for you: settings assets, the Player and Bot prefabs, a small field with
   cover, spawns, a baked NavMesh and the match objects. It then opens the scene.
4. Press Play.

To rebuild from scratch: **Tools > UnityPB > Rebuild Test Arena** (this overwrites the
generated scene, prefabs and settings).

## Multiplayer (Photon Fusion 2)

Online play uses [Photon Fusion 2](https://doc.photonengine.com/fusion/current/getting-started/sdk-download)
in host mode: one player's machine runs the game and plays too, and Photon's cloud handles
matchmaking and relaying, so nobody types an IP address. The SDK isn't in this repo, so
after cloning:

1. Download and import the **Fusion 2.1 SDK** `.unitypackage`
   ([SDK & Download](https://doc.photonengine.com/fusion/current/getting-started/sdk-download)).
2. Download and import the **Simple KCC** addon `.unitypackage`
   ([Simple KCC](https://doc.photonengine.com/fusion/v2/addons/simple-kcc)).
3. Create a free **Fusion** app on the [Photon dashboard](https://dashboard.photonengine.com/)
   and paste its App ID into the Fusion Hub (**Tools > Fusion > Fusion Hub**).

Once both packages are in, the editor switches on the `UNITYPB_FUSION` define, compiles the
networking scripts (`Assets/_Project/Scripts/Networking`) and builds
`Assets/_Project/Scenes/NetworkArena.unity`. Rebuild it any time from
**Tools > UnityPB > Rebuild Network Arena**.

To test with two players: open NetworkArena, **File > Build And Run**, press **Quick Play**
in the build, then press Play in the editor and **Quick Play** again with the same session
name. Whoever presses first hosts. Space jumps.

So far only movement and look are networked. Shooting, health, rounds and bots still run
single-player in TestArena and move across one system at a time.

## Controls

| Action | Keyboard / mouse | Gamepad |
| --- | --- | --- |
| Move | WASD | Left stick |
| Look | Mouse | Right stick |
| Fire | Left mouse | Right trigger |
| Crouch / stand | C or Left Ctrl | B / East |
| Take cover | Tap a cover marker | |

## Layers

The builder adds two layers: 8 `Body` (character controllers and visuals) and 9 `Hitbox`.
They do not collide with each other. Sight, headroom and cover-marker checks only look at
`Default`, so bunkers block sight and bodies do not.
