using System;
using UnityEngine;

public static class EventBus<T>
    where T : struct
{
    private static event Action<T> OnEvent;

    public static void Subscribe(Action<T> handler) => OnEvent += handler;

    public static void Unsubscribe(Action<T> handler) => OnEvent -= handler;

    public static void Raise(T evt)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (OnEvent == null)
            return;

        Delegate[] handlers = OnEvent.GetInvocationList();
        for (int i = 0; i < handlers.Length; i++)
        {
            try
            {
                ((Action<T>)handlers[i])(evt);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
#else
        OnEvent?.Invoke(evt);
#endif
    }
}
