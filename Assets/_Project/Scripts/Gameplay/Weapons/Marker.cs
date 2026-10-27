using System;
using UnityEngine;

public class Marker : MonoBehaviour
{
    [SerializeField]
    private WeaponData data;
    public WeaponData Data => data;

    [Required]
    [SerializeField]
    private Transform muzzle;

    [SerializeField]
    private PaintballPool pool;

    [SerializeField]
    private GameObject owner;

    private bool triggerHeld;
    private float nextFireTime;
    private Action<Paintball> returnToPool;

    public void SetTrigger(bool held) => triggerHeld = held;

    private void Awake() => returnToPool = pool.Release;

    private void Update()
    {
        if (!triggerHeld || Time.time < nextFireTime)
            return;
        nextFireTime = Time.time + 1f / data.ShotsPerSecond;
        Fire();

        
    }
    

    private void Fire()
    {
        float s = data.SpreadDegrees;
        Quaternion spread = Quaternion.Euler(
            UnityEngine.Random.Range(-s, s),
            UnityEngine.Random.Range(-s, s),
            0f
        );
        Vector3 direction = muzzle.rotation * spread * Vector3.forward;

        Paintball ball = pool.Get();
        ball.Launch(
            muzzle.position,
            direction * data.MuzzleVelocity,
            data.Gravity,
            data.MaxLifetime,
            owner,
            returnToPool
        );

        EventBus<ShotFired>.Raise(
            new ShotFired
            {
                Origin = muzzle.position,
                Shooter = owner,
                ShooterTeam = Team.TeamOf(owner),
            }
        );
    }

    
}
