# ✅ Scene Setup Checklist

Use this checklist to verify your scene is properly configured for the paintball combat system.

## Prefab Creation
- [ ] Paintball prefab exists in Assets (e.g., `Assets/_Project/Prefabs/Paintball.prefab`)
- [ ] Paintball prefab has Paintball.cs component
- [ ] Paintball prefab has a Collider component
- [ ] Paintball prefab has visual representation (mesh/sprite)
- [ ] Paintball prefab is set to deactivate when returned to pool

## PaintballPool Setup
- [ ] PaintballPool component exists in scene
- [ ] PaintballPool.prefab field is assigned to Paintball prefab
- [ ] PaintballPool prewarmCount is reasonable (default 30 is fine)
- [ ] PaintballPool maxSize is at least 2x prewarmCount (default 60 is fine)

## Player Weapon (Marker) Setup
- [ ] Player GameObject has Marker component
- [ ] Marker.pool field is assigned to the scene's PaintballPool
- [ ] Marker.muzzle field is assigned (usually a child Transform of the weapon)
- [ ] Marker.owner field is assigned to the Player GameObject
- [ ] Marker.data field is assigned to a WeaponData scriptable object

## WeaponData Setup
- [ ] WeaponData asset exists (e.g., `Assets/_Project/ScriptableObjects/PlayerWeapon.asset`)
- [ ] WeaponData.ShotsPerSecond is set (e.g., 10)
- [ ] WeaponData.MuzzleVelocity is set (e.g., 60)
- [ ] WeaponData.Gravity is set (e.g., -9.8)
- [ ] WeaponData.MaxLifetime is set (e.g., 10)
- [ ] WeaponData.SpreadDegrees is set (e.g., 1 for tight spread)

## Cover Marker Display Setup (Optional)
- [ ] CoverMarkerDisplay component exists in scene
- [ ] CoverMarkerDisplay.viewCamera is assigned (usually Main Camera)
- [ ] CoverMarkerDisplay.player is assigned (Player GameObject)
- [ ] CoverMarkerDisplay.markerPrefab is assigned (UI Button prefab)
- [ ] CoverMarkerDisplay.markerParent is assigned (Canvas RectTransform)
- [ ] CoverMarkerDisplay.playerCombatant is assigned (Combatant component on player)

## Testing
- [ ] Game runs without errors in Console
- [ ] Player can move around
- [ ] Player can fire paintballs
- [ ] Paintballs appear and move toward cursor/aiming point
- [ ] Paintballs despawn after MaxLifetime

## Troubleshooting
If any item fails:
1. Use Tools → Diagnose Scene Setup Issues
2. Check Console for error messages
3. Refer to SCENE_SETUP_GUIDE.md for detailed instructions
4. Verify all null assignments above

---
**Last Updated**: 2026-12-04  
**Related Files**: SCENE_SETUP_GUIDE.md, SceneDiagnostics.cs
