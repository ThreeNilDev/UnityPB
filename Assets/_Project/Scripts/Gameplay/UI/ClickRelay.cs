using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// A uGUI object that calls a delegate when it is pressed.
///
/// For UI that is generated at runtime, where there is nothing to wire up in
/// the inspector and a component per kind of button would be four components
/// that differ only in which method they call. `BuyMenu` builds its tabs,
/// rows and its open and close buttons out of this.
///
/// Press rather than release, to match every other control in the project:
/// the ability tiles, fire, jump and crouch all act on the down edge.
///
/// Clicked is a plain delegate rather than a UnityEvent, so `?.` is correct
/// here — the Unity fake-null problem applies to UnityEngine.Object
/// references, which this is not.
public class ClickRelay : MonoBehaviour, IPointerDownHandler
{
    public Action Clicked;

    public void OnPointerDown(PointerEventData eventData) => Clicked?.Invoke();
}
