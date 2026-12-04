using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

public static class UIInputBootstrap
{
    public static void EnsureEventSystem()
    {
        EventSystem eventSystem = Object.FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject go = new GameObject("EventSystem");
            eventSystem = go.AddComponent<EventSystem>();
        }
        eventSystem.enabled = true;

        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule != null)
        {
            inputModule.enabled = true;
            return;
        }

        BaseInputModule existingModule = eventSystem.GetComponent<BaseInputModule>();
        if (existingModule != null)
        {
            Debug.LogWarning(
                $"{eventSystem.name} uses {existingModule.GetType().Name}; disabling it and adding InputSystemUIInputModule for touch UI input.",
                eventSystem);
            existingModule.enabled = false;
        }

        inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
    }
}
