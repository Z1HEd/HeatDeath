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

    // The same for one attack, with what's known when it's fired worked out (ScalarStat.FiredBy). Itself when nothing
    // is, so most attacks share one.
    public HitterStats FiredBy(Attack attack)
    {
        ScalarStat firedDamage = damage.FiredBy(attack), firedShield = shieldDamage.FiredBy(attack),
            firedHull = hullDamage.FiredBy(attack), firedKnockback = knockback.FiredBy(attack),
            firedAngle = backstabAngle.FiredBy(attack);
        if (firedDamage == damage && firedShield == shieldDamage && firedHull == hullDamage &&
            firedKnockback == knockback && firedAngle == backstabAngle)
            return this;
        return new HitterStats(firedDamage, firedShield, firedHull, firedKnockback, firedAngle);
    }

    // The same with its base damage times as much: an effect's strength (damage over time, sized per upgrade stack).
    public HitterStats DamageTimes(float times) => new HitterStats(
        new ScalarStat(damage.Type, damage.BaseValue * times, damage.MinValue), shieldDamage.Copy(), hullDamage.Copy(),
        knockback.Copy(), backstabAngle.Copy());

    // Resolved under these modifiers instead of its owner's, for stats that belong to a shared definition (a blast an
    // effect releases, lingering damage), which are never recalculated in place.
    public HitterStats ResolvedUnder(StatModifiers modifiers)
    {
        HitterStats copy = Copy();
        copy.damage.Recalculate(modifiers);
        copy.shieldDamage.Recalculate(modifiers);
        copy.hullDamage.Recalculate(modifiers);
        copy.knockback.Recalculate(modifiers);
        copy.backstabAngle.Recalculate(modifiers);
        return copy.Resolved();
    }

    // The same, with all of the damage going to the hull (Attack.Later).
    public HitterStats PastShields() => new HitterStats(damage, NoShieldDamage, hullDamage, knockback, backstabAngle);

    // This damage, typeless, with no push (reflection, Discharge).
    public static HitterStats Typeless(ScalarStat damage) =>
        new HitterStats(damage, TypelessDamage, TypelessDamage, NoKnockback, AnywhereAbove);

    private static readonly ScalarStat TypelessDamage = ScalarStat.Fixed(1f), NoShieldDamage = ScalarStat.Fixed(0f),
        NoKnockback = ScalarStat.Fixed(0f), AnywhereAbove = ScalarStat.Fixed(90f);
}
