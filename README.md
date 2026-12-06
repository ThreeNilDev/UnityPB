# UnityPB

A networked paintball combat game in Unity 6.

## Setup

1. **Ensure Input System is enabled** (it is by default in this project)
   - Devices: keyboard/mouse and gamepad (Xbox, PlayStation)
   - Actions: Move (WASD/left stick), Look (mouse/right stick), Attack (LMB/right trigger), Crouch (Ctrl/left trigger)

2. **Build the test arena** (first run only)
   - In the Editor, go to **Tools > UnityPB > Rebuild Test Arena**
   - This creates the scene, settings, prefabs, and game managers
   - You can run this again anytime to reset the arena

3. **Play**
   - Press Play in the Editor
   - You play as Red; Blue is AI-controlled
   - 3v3 match on a 30×50 m field with procedural cover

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

| Action   | Keyboard/Mouse    | Gamepad            |
|----------|-------------------|--------------------|
| Move     | WASD              | Left Stick         |
| Look     | Mouse             | Right Stick        |
| Attack   | Left Click        | Right Trigger (RT) |
| Crouch   | Ctrl              | Left Trigger (LT)  |

## Project Structure

```
Assets/
├── _Project/
│   ├── Input/
│   │   └── PlayerControls.inputactions     # Input action mappings
│   ├── Scripts/
│   │   ├── Core/                           # Utilities, bootstrapping
│   │   ├── Debug/                          # Debug overlay, diagnostics
│   │   ├── Gameplay/                       # Game logic
│   │   │   ├── Bots/                       # AI behavior
│   │   │   ├── Combat/                     # Damage, hitboxes
│   │   │   ├── Cover/                      # Cover system
│   │   │   ├── Effects/                    # Visuals
│   │   │   ├── Match/                      # Match/round flow
│   │   │   ├── Player/                     # Player controller
│   │   │   ├── Team/                       # Team management
│   │   │   └── Weapons/                    # Weapon configs
│   │   └── Editor/
│   │       ├── TestArenaBuilder.cs         # Scene generator
│   │       ├── SceneValidator.cs           # Validation
│   │       └── SceneDiagnostics.cs         # Diagnostics
│   ├── Settings/                           # Match/weapon settings (generated)
│   ├── Prefabs/                            # Player/bot prefabs (generated)
│   └── Resources/                          # Runtime assets (if any)
├── Scenes/
│   └── TestArena.unity                     # Test scene (generated)
└── Plugins/                                # Third-party DLLs (if any)
```

## Key Features

- **New Input System**: Full keyboard/mouse and gamepad support
- **Networked gameplay**: Multiplayer ready (using Netcode for GameObjects or Mirror)
- **AI bots**: 3v3 matches with procedural team assignment
- **Cover system**: Dynamic cover placement and marker display
- **Debug UI**: In-game HUD with performance monitoring

## Development

- **C# version**: .NET Framework 4.6+
- **Unity version**: 6000.3.9f1 (or newer compatible 6.x)
- **Packages**:
  - Input System 1.14.2
  - Unity UI (uGUI) 2.0.0+
  - AI Navigation 2.0.10 (for NavMesh pathfinding)

### Running diagnostics

If the arena doesn't load correctly:
1. Go to **Tools > Diagnose Scene Setup Issues**
2. Check the Console for ❌ errors and ✓ confirmations
3. Assign missing references in the Inspector and rebuild the arena

---

**Made with ❤️ for the paintball community**
