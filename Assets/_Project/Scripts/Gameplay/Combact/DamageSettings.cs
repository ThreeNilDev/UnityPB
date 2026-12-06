using UnityEngine;

/*
 * What a hit is worth where it lands: one multiplier per hit zone, shared by
 * every body and every weapon.
 *
 * Shared rather than per-weapon on purpose. "A headshot is worth double" is a
 * rule about the game, not about the gun — it is the thing a player learns
 * once and then relies on. Putting the multipliers on WeaponData would let a
 * shotgun and a rifle disagree about what a head is, which is a balance lever
 * nobody has asked for and a rule nobody could learn. Per-weapon *damage* and
 * per-weapon *falloff* live on WeaponData, where they belong; where you hit
 * lives here. If one weapon ever genuinely needs its own zone behaviour, it
 * can carry an override and fall back to this.
 *
 * **Named fields, not an array indexed by HitZone.** That is deliberate and
 * it is known risk 8 in CLAUDE.md: Unity serialises an enum as its integer, so
 * a `float[]` indexed by `(int)zone` silently repoints itself the moment
 * anybody inserts a value into the middle of HitZone. A switch over names
 * survives a reorder, and the asset stays readable in the inspector besides.
 *
 * Deterministic and stateless, so it is safe to read from a networked
 * simulation: same hit, same zone, same number, on every machine.
 */
[CreateAssetMenu(menuName = "UnityPB/Damage Settings", fileName = "DamageSettings")]
public class DamageSettings : ScriptableObject
{
    [Tooltip("Multiplier for a hit to the head. The one number here that is a real decision: at 2x a 20-damage sidearm kills in three.")]
    [SerializeField]
    private float head = 2f;

    [Tooltip("Multiplier for a hit to the torso. The baseline, so weapon damage reads as torso damage.")]
    [SerializeField]
    private float torso = 1f;

    [Tooltip("Multiplier for a hit to an arm. Below torso: a limb is the edge of the silhouette, and rewarding it equally would make aiming for centre mass pointless.")]
    [SerializeField]
    private float arm = 0.75f;

    [Tooltip("Multiplier for a hit to the legs. Slightly above arms, because legs are a bigger part of a standing body and a crouched one is mostly legs.")]
    [SerializeField]
    private float legs = 0.85f;

    [Tooltip("The least any hit that connects can take off, after the zone multiplier and range falloff. A shot that hits and does nothing reads as a miss, which is worse than a small number.")]
    [SerializeField]
    private float minimumDamage = 1f;

    public float MinimumDamage => minimumDamage;

    /// The multiplier for one zone. Unknown zones count as torso, so a zone
    /// added to HitZone later does something sensible before anybody gives it
    /// a number here.
    public float Multiplier(HitZone zone)
    {
        switch (zone)
        {
            case HitZone.Head: return head;
            case HitZone.Arm: return arm;
            case HitZone.Legs: return legs;
            default: return torso;
        }
    }

    /// Damage scaled for where it landed, floored so a connecting shot always
    /// costs something. A zero or negative amount stays zero: the floor is for
    /// hits that were whittled down, not a way to turn nothing into damage.
    public float Apply(float damage, HitZone zone)
    {
        if (damage <= 0f)
            return 0f;

        return Mathf.Max(minimumDamage, damage * Multiplier(zone));
    }

    /// The same thing without needing an asset to exist. Null means every zone
    /// counts the same, which is what a hand-built scene with no settings
    /// asset should do rather than take no damage at all.
    public static float Scale(DamageSettings settings, float damage, HitZone zone)
    {
        if (settings != null)
            return settings.Apply(damage, zone);

        return Mathf.Max(0f, damage);
    }
}
