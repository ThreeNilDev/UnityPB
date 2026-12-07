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

    [SerializeField, Required]
    private PaintballPool pool;

    [SerializeField]
    private GameObject owner;

    private bool triggerHeld;
    private float nextFireTime;
    private Action<Paintball> returnToPool;

    /// Which shot this is, and the only input to its spread. A plain counter
    /// here; under Fusion it is the tick, so re-running a tick re-fires the
    /// same shot rather than a fresh one.
    private int shotSeed;

    public void SetTrigger(bool held) => triggerHeld = held;

    private void Awake()
    {
        if (pool == null)
        {
            Debug.LogError($"{name}: Marker requires a PaintballPool reference.", this);
            enabled = false;
            return;
        }

        returnToPool = pool.Release;
    }

    private void Update()
    {
        if (!triggerHeld || Time.time < nextFireTime || !pool.IsReady)
            return;
        nextFireTime = Time.time + 1f / data.ShotsPerSecond;
        Fire();

        
    }
    

    private void Fire()
    {
        if (pool == null || !pool.IsReady)
        {
            Debug.LogError($"{name}: Cannot fire - PaintballPool is not ready.", this);
            return;
        }

        Paintball ball = pool.Get();
        if (ball == null)
        {
            Debug.LogError($"{name}: Failed to get paintball from pool.", this);
            return;
        }

        // Deterministic, not rolled: see WeaponSpread. TestArena has no
        // runner in it, but it is where the mechanic is proved, so it uses
        // the same shot the networked marker will.
        Quaternion spread = WeaponSpread.Rotation(data.SpreadDegrees, shotSeed);
        shotSeed++;
        Vector3 direction = muzzle.rotation * spread * Vector3.forward;

        ball.Launch(
            muzzle.position,
            direction * data.MuzzleVelocity,
            data.Gravity,
            data.MaxLifetime,
            owner,
            data,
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
