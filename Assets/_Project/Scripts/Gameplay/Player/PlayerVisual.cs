using UnityEngine;

/*
 * Keeps the visible capsule matching the CharacterController exactly:
 * height, radius and lean offset. Nothing here decides anything — it
 * only mirrors the collider, so what you see is always what can be hit.
 */
[RequireComponent(typeof(CharacterController))]
public class PlayerVisual : MonoBehaviour
{
    [SerializeField]
    private Transform visual;

    [SerializeField]
    private float skinCompensation = 0.08f;

    private CharacterController controller;

    private void Awake() => controller = GetComponent<CharacterController>();

    [SerializeField]
    private Transform hitboxRoot;

    private void LateUpdate()
    {
        Vector3 center = controller.center;

        visual.localPosition = center + Vector3.down * skinCompensation;
        float xz = controller.radius / 0.5f;
        visual.localScale = new Vector3(xz, controller.height * 0.5f, xz);

        if (hitboxRoot != null)
            hitboxRoot.localPosition = new Vector3(center.x, 0f, center.z);
    }
}
