using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class SceneValidator
{
    [MenuItem("Tools/Validate Scene References")]
    private static void Validate()
    {
        int problems = 0;

        MonoBehaviour[] all = Object.FindObjectsByType<MonoBehaviour>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MonoBehaviour mb in all)
        {
            if (mb == null) continue;

            foreach (FieldInfo field in mb.GetType().GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!field.IsDefined(typeof(RequiredAttribute), true)) continue;

                if (typeof(Object).IsAssignableFrom(field.FieldType))
                {
                    if (field.GetValue(mb) as Object == null)
                        problems += Report(mb, $"{field.Name} is not assigned");
                }
                else if (field.FieldType.IsArray
                    && typeof(Object).IsAssignableFrom(field.FieldType.GetElementType()))
                {
                    Object[] array = field.GetValue(mb) as Object[];

                    if (array == null || array.Length == 0)
                        problems += Report(mb, $"{field.Name} is empty");
                    else
                        for (int i = 0; i < array.Length; i++)
                            if (array[i] == null)
                                problems += Report(mb, $"{field.Name}[{i}] is empty");
                }
            }
        }

        Debug.Log(problems == 0
            ? "Scene validation passed."
            : $"Scene validation found {problems} problem(s).");
    }

    private static int Report(MonoBehaviour mb, string message)
    {
        Debug.LogError($"{Path(mb.gameObject)} → {mb.GetType().Name}.{message}", mb);
        return 1;
    }

    private static string Path(GameObject go)
    {
        string path = go.name;
        for (Transform t = go.transform.parent; t != null; t = t.parent) path = $"{t.name}/{path}";
        return path;
    }
}