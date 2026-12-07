using UnityEngine;

/*
 * The marks hits leave behind. A fixed ring of quads, reused oldest-first,
 * parented to whatever was hit so a mark on a body travels with it.
 *
 * On the size: these used to be 0.3 to 0.6 m across, which is wider than the
 * torso hitbox they were usually drawn on. That made them useless for the one
 * job they are actually good at -- saying *where* a shot landed. A splat the
 * size of the body only tells you that something hit the body, and when the
 * question is "did that go in the head or the chest" it is no answer at all.
 *
 * So they are the size of the ball now. The cast radius is 0.05 m and the
 * visible ball is 0.1 m across, so 0.1 to 0.16 is the impact area give or
 * take, which is the number these should always have followed.
 */

public class SplatManager : MonoBehaviour
{
    [SerializeField] private GameObject splatPrefab;
    [SerializeField] private int maxSplats = 100;
    [SerializeField] private float surfaceOffset = 0.01f;
    [Tooltip("How wide a mark is, in metres. Matched to the ball rather than to the body: a splat wider than the hitbox cannot say which zone was hit.")]
    [SerializeField] private Vector2 sizeRange = new Vector2(0.1f, 0.16f);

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