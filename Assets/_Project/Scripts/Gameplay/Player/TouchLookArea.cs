using UnityEngine;
using UnityEngine.EventSystems;

public class TouchLookArea : MonoBehaviour, IDragHandler
{
    [SerializeField] private PlayerLook look;
    [SerializeField] private float degreesPerScreenHeight = 180f;

    public void OnDrag(PointerEventData eventData)
    {
        Vector2 delta = eventData.delta / Screen.height * degreesPerScreenHeight;
        look.AddLook(delta);
    }
}