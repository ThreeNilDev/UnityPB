# Paintball System Setup Guide

## Problem Summary
The game runs but shooting doesn't work and you see errors like:
```
ArgumentException: The Object you want to instantiate is null.
UnityEngine.Object.Instantiate[T] (T original, UnityEngine.Transform parent)
PaintballPool.Create () (at Assets/_Project/Scripts/Core/PaintballPool.cs:38)
```

## Root Cause
The required prefab and component references are not assigned in the Unity Inspector. This happened because the new combat/weapon system was added in code but the scene wasn't updated with the proper setup.

## Solution

### Step 1: Create the Paintball Prefab
1. If you don't have a Paintball prefab yet:
   - Create a new GameObject in your scene
   - Name it "Paintball"
   - Add the `Paintball` component from `Assets/_Project/Scripts/Gameplay/Weapons/Paintball.cs`
   - Add a Sphere collider (set as trigger or regular, depending on your design)
   - Add a visual element (sphere mesh or model)
   - Set appropriate layer (e.g., "Paintball" or "Projectile")
   - Drag this GameObject into your Assets folder to create a prefab
   - Delete the instance from the scene

### Step 2: Setup PaintballPool
1. Find the PaintballPool component in your scene (should be on a manager GameObject)
2. In the Inspector, assign the Paintball prefab you created to the `prefab` field
3. Optionally adjust:
   - `Prewarm Count` (default 30) - how many paintballs to create at startup
   - `Max Size` (default 60) - maximum paintballs that can exist simultaneously

### Step 3: Setup Marker (Weapon)
1. Find your Player's weapon GameObject (should have the Marker component)
2. In the Marker component's Inspector, assign the PaintballPool instance to the `pool` field
3. Verify other Marker fields are set:
   - `muzzle` - Transform for the gun barrel/fire point
   - `data` - WeaponData scriptable object with firing parameters
   - `owner` - The player GameObject

### Step 4: Setup Cover Marker Display (if using cover mechanics)
1. Find the CoverMarkerDisplay component in your scene
2. Assign these required fields in the Inspector:
   - `viewCamera` - Your main camera
   - `player` - The player GameObject
   - `markerPrefab` - A UI Button prefab for cover markers
   - `markerParent` - A Canvas RectTransform to hold the markers
   - `playerCombatant` - The Combatant component on the player

## Verification

### Method 1: Run Diagnostics (Recommended)
1. Go to **Tools → Diagnose Scene Setup Issues** in the menu bar
2. Check the Console for any ❌ errors
3. Follow the instructions for any missing assignments

### Method 2: Manual Check
1. Play the game and try to shoot
2. If shooting works, the setup is complete
3. If shooting still doesn't work, check the Console for error messages about missing assignments

## Common Issues

### Issue: "Cannot create paintball - prefab is null"
**Solution**: The PaintballPool prefab field is not assigned. Follow Step 2 above.

### Issue: "Failed to get paintball from pool"
**Solution**: Either the prefab is null, or the pool isn't initialized. Check the PaintballPool setup in Step 2.

### Issue: Marker says "Cannot fire - PaintballPool is not ready"
**Solution**: 
- Make sure the Marker's `pool` field references an actual PaintballPool instance
- Ensure the PaintballPool's prefab is assigned
- Check that both components are on active GameObjects

### Issue: CoverMarkerDisplay initialization errors
**Solution**: One or more required fields are not assigned. Refer to Step 4 and verify all 5 fields are set.

## Additional Notes

- The error handling has been improved to prevent cascade failures
- Null prefab/reference errors are now caught early with descriptive messages
- If a required field is null, the component disables itself gracefully

## For Developers

The following files were modified to improve error handling:
- `PaintballPool.cs` - Added defensive null checks in `Create()` and `Get()`
- `Marker.cs` - Added validation before attempting to fire

New diagnostic tool:
- `SceneDiagnostics.cs` - Editor script to check all required assignments
