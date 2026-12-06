using System;
using UnityEngine;

public class Paintball : MonoBehaviour
{
    [SerializeField]
    private float radius = 0.05f;

    [SerializeField]
    private LayerMask hitLayers = ~0;

    private Vector3 velocity;
    private float gravity;
    private float timeLeft;
    private GameObject owner;
    private Action<Paintball> onFinished;

    /// Where the shot started, kept so the distance it flew can be measured
    /// at impact. One subtraction when it lands, rather than accumulating a
    /// running total every frame — and straight-line distance from the muzzle
    /// is what range falloff is about anyway, not the length of the arc.
    private Vector3 origin;

    /// The weapon that fired this, for its damage and its falloff. The asset
    /// is shared by every shot from every body, which is fine: it is read
    /// only, and nothing per-shot is kept on it.
    private WeaponData weapon;

    public void Launch(
        Vector3 position,
        Vector3 velocity,
        float gravity,
        float lifetime,
        GameObject owner,
        WeaponData weapon,
        Action<Paintball> onFinished
    )
    {
        transform.position = position;
        origin = position;
        this.velocity = velocity;
        this.gravity = gravity;
        timeLeft = lifetime;
        this.owner = owner;
        this.weapon = weapon;
        this.onFinished = onFinished;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        timeLeft -= dt;
        if (timeLeft <= 0f)
        {
            Finish();
            return;
        }

        velocity.y += gravity * dt;
        Vector3 step = velocity * dt;

        //Why sphere-cast each frame instead of just moving? A ball at 60 m/s moves 2 metres per frame at 30 fps,
        //so it could jump straight through a thin wall. The cast checks the whole path between this frame and the next.
        if (
            Physics.SphereCast(
                transform.position,
                radius,
                step.normalized,
                out RaycastHit hit,
                step.magnitude,
                hitLayers,
                QueryTriggerInteraction.Ignore
            )
        )
        {
            float distance = Vector3.Distance(origin, hit.point);

            var hitInfo = new PaintballHit
            {
                Point = hit.point,
                Normal = hit.normal,
                Target = hit.collider.gameObject,
                Shooter = owner,
                Distance = distance,

                // Falloff is the weapon's business and belongs here, where
                // the distance is known. The hit zone's multiplier is not: it
                // is applied by Health, which is the only thing that knows
                // which hitbox was struck. Without a weapon the shot does
                // nothing, which is visible in testing rather than silently
                // lethal.
                Damage = weapon != null ? weapon.DamageAt(distance) : 0f,
            };

            if (hit.collider.TryGetComponent(out IHittable hittable))
                hittable.TakeHit(hitInfo);

            EventBus<PaintballHit>.Raise(hitInfo);
            Finish();
            return;
        }

        transform.position += step;
    }

    //Why does Finish() clear the callback first? So a ball can never be returned to the pool twice.
    // A double return is a nasty pooling bug where two guns end up firing the same ball.
    private void Finish()
    {
        Action<Paintball> callback = onFinished;
        onFinished = null;
        callback?.Invoke(this);
    }
}
