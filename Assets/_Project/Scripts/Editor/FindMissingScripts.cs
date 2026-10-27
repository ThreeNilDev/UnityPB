using UnityEditor;
using UnityEngine;

public static class FindMissingScripts
{
    [MenuItem("Tools/Find Missing Scripts In Scene")]
    private static void FindInScene()
    {
        GameObject[] all = Object.FindObjectsByType<GameObject>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        int found = 0;
        foreach (GameObject go in all)
        {
            Component[] components = go.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] != null) continue;
                Debug.Log($"Missing script on: {GetPath(go)}", go);
                found++;
            }
        }

        Debug.Log(found == 0 ? "No missing scripts in scene." : $"{found} found in scene.");
    }

    [MenuItem("Tools/Find Missing Scripts In Prefabs")]
    private static void FindInPrefabs()
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        int found = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                Component[] components = t.GetComponents<Component>();
                for (int i = 0; i < components.Length; i++)
                {
                    if (components[i] != null) continue;
                    Debug.Log($"Missing script in prefab: {path} → {t.name}", prefab);
                    found++;
                }
            }
        }

        Debug.Log(found == 0 ? "No missing scripts in prefabs." : $"{found} found in prefabs.");
    }

    private static string GetPath(GameObject go)
    {
        string path = go.name;
        Transform t = go.transform.parent;
        while (t != null)
        {
            path = $"{t.name}/{path}";
            t = t.parent;
        }
        return path;
    }
}