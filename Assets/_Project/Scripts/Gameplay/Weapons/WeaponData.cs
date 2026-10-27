using UnityEngine;

[CreateAssetMenu(menuName = "Paintball/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [SerializeField] private float muzzleVelocity = 60f;
    [SerializeField] private float shotsPerSecond = 8f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private float maxLifetime = 3f;
    [SerializeField, Range(0f, 5f)] private float spreadDegrees = 1f;

    public float MuzzleVelocity => muzzleVelocity;
    public float ShotsPerSecond => shotsPerSecond;
    public float Gravity => gravity;
    public float MaxLifetime => maxLifetime;
    public float SpreadDegrees => spreadDegrees;
}