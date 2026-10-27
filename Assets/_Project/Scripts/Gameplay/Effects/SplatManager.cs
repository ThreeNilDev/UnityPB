using UnityEngine;

public class SplatManager : MonoBehaviour
{
    [SerializeField] private GameObject splatPrefab;
    [SerializeField] private int maxSplats = 100;
    [SerializeField] private float surfaceOffset = 0.01f;
    [SerializeField] private Vector2 sizeRange = new Vector2(0.3f, 0.6f);

    private Transform[] splats;
    private int nextIndex;

    private void Awake()
    {
        splats = new Transform[maxSplats];
        for (int i = 0; i < maxSplats; i++)
        {
            GameObject splat = Instantiate(splatPrefab, transform);
            splat.SetActive(false);
            splats[i] = splat.transform;
        }
    }

    private void OnEnable()  => EventBus<PaintballHit>.Subscribe(HandleHit);
    private void OnDisable() => EventBus<PaintballHit>.Unsubscribe(HandleHit);

    private void HandleHit(PaintballHit hit)
    {
        Transform splat = splats[nextIndex];
        nextIndex = (nextIndex + 1) % maxSplats;

        splat.SetParent(transform, false);   // come home first

        Quaternion facing = Quaternion.LookRotation(-hit.Normal);
        Quaternion spin = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        splat.SetPositionAndRotation(hit.Point + hit.Normal * surfaceOffset, facing * spin);

        float size = Random.Range(sizeRange.x, sizeRange.y);
        splat.localScale = new Vector3(size, size, 1f);
        splat.gameObject.SetActive(true);

        splat.SetParent(hit.Target != null ? hit.Target.transform : transform, true);
    }
}