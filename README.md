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
