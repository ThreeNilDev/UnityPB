using UnityEngine;

/*
 * One weapon's numbers. How the shot flies, and what it is worth when it
 * lands.
 *
 * Damage is per weapon and falloff is per weapon, because that is the whole
 * difference between a sidearm and a marksman rifle. Where you hit is not:
 * the hit zone multipliers are one shared DamageSettings asset, for the
 * reasons in that file.
 */
/// What kind of thing a weapon is, which decides whether it fires at all.
///
/// **Append only.** Unity serialises an enum as its integer, so every
/// committed weapon asset holds a position rather than a meaning -- known
/// risk 8, and the same rule GlyphShape, AbilityKind and HitZone live by.
/// Projectile is 0 so that every asset written before this existed, which is
/// all of them, reads back as what it was.
public enum WeaponKind
{
    Projectile = 0,
    Melee = 1,
}

[CreateAssetMenu(menuName = "Paintball/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Tooltip("Whether this throws something or is swung. A melee weapon never fires: Marker and NetMarker refuse the trigger outright rather than spawning a shot with a silly muzzle velocity, and the ballistics below are simply unread on one.")]
    [SerializeField] private WeaponKind kind = WeaponKind.Projectile;

    [Tooltip("Whether holding this pulls the camera back behind the shoulder. Shadowrun's rule, and the reason ViewPerspective exists at all: the katana is a third-person weapon and the guns are not. A property of the weapon rather than a flag on the body, so a second melee weapon gets it for nothing.")]
    [SerializeField] private bool thirdPerson = false;

    [Tooltip("Optional. The locomotion clips to use while this weapon is out. Empty means the body's own set. A great sword is a whole-body stance, not an arm pose, so it needs its own run and walk rather than a masked layer over the gun's.")]
    [SerializeField] private AnimatorOverrideController animationSet;

    [Header("Ballistics")]
    [SerializeField] private float muzzleVelocity = 60f;
    [SerializeField] private float shotsPerSecond = 8f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField] private float maxLifetime = 3f;
    [SerializeField, Range(0f, 5f)] private float spreadDegrees = 1f;

    [Tooltip("The shot's own size, used by the cast that moves it. Not a hitbox: it is how fat the line between one step and the next is, so a bigger ball is harder to thread through a gap.")]
    [SerializeField] private float radius = 0.05f;

    [Tooltip("What a shot can hit. Default plus Hitbox, and deliberately not Body: the capsule a body walks around in sits on Body, and a shot that stopped on it would never reach the hitbox it encloses.")]
    [SerializeField] private LayerMask hitLayers = (1 << 0) | (1 << 9);

    [Header("Damage")]
    [Tooltip("Damage for a torso hit at close range, before the hit zone multiplier and before falloff. Against 100 health this is the number that says how many shots a body takes.")]
    [SerializeField] private float damage = 20f;

    [Tooltip("Metres within which the shot does its full damage. Inside this there is no falloff at all.")]
    [SerializeField] private float fullDamageRange = 25f;

    [Tooltip("Metres at which damage has fallen the whole way to minimumFraction, and past which it falls no further. At or below fullDamageRange, falloff is off.")]
    [SerializeField] private float falloffRange = 60f;

    [Tooltip("The least a shot does at any distance, as a fraction of damage. Never 0: a weapon that does nothing at range is a weapon with a hard edge the player cannot see.")]
    [SerializeField, Range(0f, 1f)] private float minimumFraction = 0.5f;

    public WeaponKind Kind => kind;

    /// Whether this is swung rather than fired. The one question the rest of
    /// the code asks, so it is asked once here rather than compared against an
    /// enum value in four places.
    public bool IsMelee => kind == WeaponKind.Melee;

    /// Whether holding this puts the camera behind the shoulder.
    public bool ThirdPerson => thirdPerson;

    /// The locomotion set to wear while this is held, or null for the
    /// body's own.
    ///
    /// On the weapon rather than in the body, which is the same bargain
    /// ThirdPerson strikes and for the same reason: a third weapon with its
    /// own stance then costs an asset and no code, and CharacterAnimator
    /// never grows a switch over which weapon is out.
    public AnimatorOverrideController AnimationSet => animationSet;

    public float MuzzleVelocity => muzzleVelocity;
    public float ShotsPerSecond => shotsPerSecond;
    public float Gravity => gravity;
    public float MaxLifetime => maxLifetime;
    public float SpreadDegrees => spreadDegrees;
    public float Radius => radius;
    public LayerMask HitLayers => hitLayers;

    /// The fixed numbers a shot from this weapon flies by, in the form
    /// ProjectileSim wants them. Built fresh rather than cached: it is three
    /// field reads into a readonly struct, and a cache would be one more
    /// thing to invalidate while tuning in the inspector.
    public ShotRules Rules => new ShotRules(gravity, radius, hitLayers, maxLifetime);

    public float Damage => damage;
    public float FullDamageRange => fullDamageRange;
    public float FalloffRange => falloffRange;
    public float MinimumFraction => minimumFraction;

    /// Damage at a distance, before the hit zone multiplier.
    ///
    /// Linear between the two ranges and flat outside them, which is enough
    /// shape to tell a shotgun from a rifle and has no curve asset to keep in
    /// step. A curve can replace the middle of this later without any caller
    /// knowing.
    ///
    /// Pure arithmetic on serialised numbers, so two machines handed the same
    /// distance get the same damage. That is a netcode requirement, not a
    /// nicety: damage worked out from anything local — a measured velocity, a
    /// random roll — desyncs.
    public float DamageAt(float distance)
    {
        // The second test is a misconfiguration guard as much as a shortcut:
        // ranges the wrong way round would otherwise divide by a negative.
        if (distance <= fullDamageRange || falloffRange <= fullDamageRange)
            return damage;

        float t = Mathf.Clamp01((distance - fullDamageRange) / (falloffRange - fullDamageRange));
        return damage * Mathf.Lerp(1f, minimumFraction, t);
    }
}
