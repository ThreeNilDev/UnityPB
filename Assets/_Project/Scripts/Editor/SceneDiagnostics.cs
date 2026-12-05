using UnityEngine;
using UnityEditor;

public class SceneDiagnostics
{
    [MenuItem("Tools/Diagnose Scene Setup Issues")]
    public static void DiagnoseScene()
    {
        Debug.Log("=== Scene Setup Diagnostics ===\n");

        // Check for PaintballPool
        PaintballPool pool = Object.FindFirstObjectByType<PaintballPool>();
        if (pool != null)
        {
            var prefabField = pool.GetType().GetField("prefab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var prefabValue = prefabField?.GetValue(pool);

            if (prefabValue == null)
            {
                Debug.LogError("❌ PaintballPool: 'prefab' field is NOT assigned. Required: Assign a Paintball prefab.");
            }
            else
            {
                Debug.Log("✓ PaintballPool: 'prefab' field is assigned.");
            }

            if (!pool.IsReady)
            {
                Debug.LogWarning("⚠ PaintballPool: Pool is not ready. Check if prefab is assigned and Awake() completed successfully.");
            }
            else
            {
                Debug.Log("✓ PaintballPool: Pool is ready.");
            }
        }
        else
        {
            Debug.LogError("❌ PaintballPool: Not found in scene. Required: Add PaintballPool component to a GameObject.");
        }

        // Check for Marker
        Marker[] markers = Object.FindObjectsByType<Marker>(FindObjectsSortMode.None);
        if (markers.Length > 0)
        {
            foreach (Marker marker in markers)
            {
                var poolField = marker.GetType().GetField("pool", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var poolValue = poolField?.GetValue(marker);

                if (poolValue == null)
                {
                    Debug.LogError($"❌ Marker ({marker.name}): 'pool' field is NOT assigned. Required: Assign the PaintballPool instance.");
                }
                else
                {
                    Debug.Log($"✓ Marker ({marker.name}): 'pool' field is assigned.");
                }
            }
        }
        else
        {
            Debug.LogWarning("⚠ Marker: No Marker components found in scene. This is OK if you don't have weapons yet.");
        }

        // Check for CoverMarkerDisplay
        CoverMarkerDisplay coverDisplay = Object.FindFirstObjectByType<CoverMarkerDisplay>();
        if (coverDisplay != null)
        {
            var fields = new[] { "viewCamera", "player", "markerPrefab", "markerParent", "playerCombatant" };
            int missingCount = 0;

            foreach (var fieldName in fields)
            {
                var field = coverDisplay.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var value = field?.GetValue(coverDisplay);

                if (value == null)
                {
                    Debug.LogError($"❌ CoverMarkerDisplay: '{fieldName}' field is NOT assigned.");
                    missingCount++;
                }
            }

            if (missingCount == 0)
            {
                Debug.Log("✓ CoverMarkerDisplay: All required fields are assigned.");
            }
            else
            {
                Debug.LogError($"❌ CoverMarkerDisplay: {missingCount} required field(s) are NOT assigned.");
            }
        }
        else
        {
            Debug.LogWarning("⚠ CoverMarkerDisplay: Not found in scene. This is OK if cover UI is not needed yet.");
        }

        Debug.Log("\n=== Diagnosis Complete ===");
        Debug.Log("If you see ❌ errors, follow the instructions above to assign the missing references in the Inspector.");
    }
}
