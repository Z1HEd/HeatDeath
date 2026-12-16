using System;
using System.Collections.Generic;
using UnityEngine;

// What something hits with, as stats upgrades change: damage, damage types, knockback, and backstab angle. Weapons,
// the core (rams), and blasts each own one, and an attack carries a resolved copy. Bonuses that depend on the hit (per
// unit of distance, against debuffed targets, from behind) are modifiers on these with a hit condition.
[Serializable]
public class HitterStats
{
    [SerializeField] private ScalarStat damage;
    [Tooltip("Damage type: how much of the damage shields take. 0 or less bypasses them.")]
    [SerializeField] private ScalarStat shieldDamage;
    [Tooltip("Damage type: how much of the damage the hull takes.")]
    [SerializeField] private ScalarStat hullDamage;
    [SerializeField] private ScalarStat knockback;
    [Tooltip("How far from straight behind the target (straight above it: enemies face down) a hit still counts as " +
             "from behind (FromBehindCondition), in degrees. 90: anywhere above the target. More reaches round its " +
             "sides.")]
    [SerializeField] private ScalarStat backstabAngle;

    // Typeless (1x to shields and hull), from behind anywhere above the target. Weapons' knockback is its own stat
    // type (ProjectileKnockback), so upgrades tell it apart from ramming knockback.
    public HitterStats(float damage, float knockback, StatType knockbackType = StatType.Knockback)
        : this(new ScalarStat(StatType.Damage, damage, 0f),
            new ScalarStat(StatType.ShieldDamageMultiplier, 1f, -1f),
            new ScalarStat(StatType.HPDamageMultiplier, 1f, -1f),
            new ScalarStat(knockbackType, knockback, 0f),
            new ScalarStat(StatType.BackstabAngle, 90f, 0f)) { }

    public HitterStats() : this(0f, 0f) { }

    private HitterStats(ScalarStat damage, ScalarStat shieldDamage, ScalarStat hullDamage, ScalarStat knockback,
        ScalarStat backstabAngle)
    {
        this.damage = damage;
        this.shieldDamage = shieldDamage;
        this.hullDamage = hullDamage;
        this.knockback = knockback;
        this.backstabAngle = backstabAngle;
    }

    public ScalarStat Damage => damage;
    public ScalarStat ShieldDamage => shieldDamage;
    public ScalarStat HullDamage => hullDamage;
    public ScalarStat Knockback => knockback;
    public ScalarStat BackstabAngle => backstabAngle;

    public void CollectStats(List<IStat> stats)
    {
        stats.Add(damage);
        stats.Add(shieldDamage);
        stats.Add(hullDamage);
        stats.Add(knockback);
        stats.Add(backstabAngle);
    }

    // The stats as they are now, for an attack to carry (ScalarStat.Resolved).
    public HitterStats Resolved() => new HitterStats(damage.Resolved(), shieldDamage.Resolved(),
        hullDamage.Resolved(), knockback.Resolved(), backstabAngle.Resolved());

    // New stats with the same types, bases, and minimums, without modifiers until they're recalculated.
    public HitterStats Copy() => new HitterStats(damage.Copy(), shieldDamage.Copy(), hullDamage.Copy(),
        knockback.Copy(), backstabAngle.Copy());

    // This damage, typeless, with no push (reflection, damage over time).
    public static HitterStats Typeless(ScalarStat damage) =>
        new HitterStats(damage, TypelessDamage, TypelessDamage, NoKnockback, AnywhereAbove);

    private static readonly ScalarStat TypelessDamage = ScalarStat.Fixed(1f), NoKnockback = ScalarStat.Fixed(0f),
        AnywhereAbove = ScalarStat.Fixed(90f);
}
