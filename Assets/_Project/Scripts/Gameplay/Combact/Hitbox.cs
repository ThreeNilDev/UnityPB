using UnityEngine;

/*
 * One hittable volume on a body. Forwards hits, tagged with its zone, to
 * the Health it belongs to.
 *
 * The owner is found by walking up the hierarchy rather than assigned in
 * the Inspector: copying a hitbox set between bots kept the old owner, and
 * hits on one bot quietly landed on another.
 */
[RequireComponent(typeof(Collider))]
public class Hitbox : MonoBehaviour, IHittable
{
    [SerializeField] private HitZone zone = HitZone.Torso;

    private Collider volume;
    private Health owner;

    // Resolved lazily: stance hitbox sets start inactive, and an inactive object never runs Awake.
    private Collider Volume => volume != null ? volume : (volume = GetComponent<Collider>());
    private Health Owner => owner != null ? owner : (owner = GetComponentInParent<Health>(true));

    public HitZone Zone => zone;
    public Vector3 Center => Volume.bounds.center;

    public void TakeHit(PaintballHit hit)
    {
        if (Owner == null)
        {
            Debug.LogError($"{name}: hit landed but there is no Health above this hitbox.", this);
            return;
        }

        Owner.TakeHit(hit, zone);
    }
}
