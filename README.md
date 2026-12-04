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
