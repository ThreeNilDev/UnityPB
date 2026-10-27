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

    public void Launch(
        Vector3 position,
        Vector3 velocity,
        float gravity,
        float lifetime,
        GameObject owner,
        Action<Paintball> onFinished
    )
    {
        transform.position = position;
        this.velocity = velocity;
        this.gravity = gravity;
        timeLeft = lifetime;
        this.owner = owner;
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
            var hitInfo = new PaintballHit
            {
                Point = hit.point,
                Normal = hit.normal,
                Target = hit.collider.gameObject,
                Shooter = owner,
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
