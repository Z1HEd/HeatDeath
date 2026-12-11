using System;
using System.Collections.Generic;
using UnityEngine;

public enum StatType
{
	None = 0,
	Health = 1,
	Shields = 2,
	ShieldRegen = 3,
	Thrust = 4,
	MaxSpeed = 5,
	Damage = 6,
	Knockback = 7,
	Cooldown = 8,
	ProjectileSpeed = 9,
	BackstabMultiplier = 10,
	ProjectileKnockback = 11,
	ProjectileCount = 12,
	Range = 13,
	ProjectileSpread = 14,
	CanAim = 15,
	ProjectilePiercing = 16,
	Lifetime = 17,
	ShieldDamageMultiplier = 18,
	HPDamageMultiplier = 19,
	BlastDiameter = 20,
	SeekingRange = 21,
	TimeScale = 22,
	HPRegen = 23,
    Duration = 24,
    EffectMultiplier = 25,
    Invincibility = 26,
    XPGain = 27,
    ShieldRegenDelay = 28,
    ShieldRechargeTime = 29,
    ShieldRechargeSpeed = 30,
    HardenedShields = 31,
    DamageTakenMultiplier = 32,
    ChainTargets = 33,
    PercentMaxHullDamage = 34,
    DistanceDamage = 35,
    MultiHitDamage = 36,
    ExecuteDamage = 37,
    DebuffedTargetDamage = 38,
    FocusDamage = 39,
    FocusMaxStacks = 40,
    MomentumFireRate = 41,
    MomentumDuration = 42,
    ProjectileDirections = 43,
    DirectionArc = 44,
    PercentShieldsDamage = 45,
    ChainJumpRange = 46,
    ChainJumpDamage = 47,
    MultiHitMaxStacks = 48,
    DischargeDamage = 49,
    DischargeTargets = 50,
    ShieldsOffline = 51,
    Drag = 52,
    HPRegenPercent = 53,
    ShieldRegenPercent = 54,
    UpgradeLuck = 55,
    ShieldDamageTaken = 56,
    HullDamageTaken = 57,
    HullDamageReflection = 58,
    ShieldDamageReflection = 59,
    RepairHull = 60,
    RepairShields = 61,
    KnockbackResistance = 62,
    Lifesteal = 63,
    Untargetable = 64,
    BackstabAngle = 65,
    HullRepairDelay = 66,
    HullRepairTime = 67,
    HullRepairSpeed = 68,
    SteadyDamage = 69,
    OwnHullDamage = 70,
    Anchored = 71,
    // Extra pulls each tether makes after its first (Tether's Echoing Pull).
    TetherPulls = 72,
}

[Serializable]
public struct StatModifier
{
    public float Flat;
    public float Percent;
    public StatModifier(float flat, float percent)
    {
        Flat = flat;
        Percent = percent;
    }

    public static StatModifier operator*(StatModifier left, float right) 
    {
        return new StatModifier(left.Flat * right, left.Percent * right);
    }

    // Flats add up. Percents multiply as factors, so a -100% stays exactly -100% whatever else applies.
    // A percent below -100% (say, scaled up by a multiplier) counts as -100%: two negative factors
    // would otherwise multiply into a positive one.
    public static StatModifier Combine(StatModifier a, StatModifier b)
    {
        float factor = Mathf.Max(0f, 1f + a.Percent / 100f) * Mathf.Max(0f, 1f + b.Percent / 100f);
        return new StatModifier(a.Flat + b.Flat, (factor - 1f) * 100f);
    }

    // A stat's value with this modifier. Divide rather than multiply by 0.01f, which is inexact: -100% has to give
    // exactly 0.
    public float ApplyTo(float baseValue, float minValue) =>
        Mathf.Max(minValue, (baseValue + Flat) * (1f + Percent / 100f));
}

// What effects give one module's stats, rebuilt on every recalculation: plain modifiers by stat, and modifiers with a
// hit condition, which a HitStat checks for each hit (less damage from explosions, from rams).
public sealed class StatModifiers
{
    private readonly Dictionary<StatType, StatModifier> plain = new Dictionary<StatType, StatModifier>();
    private readonly List<(StatType stat, HitCondition condition, StatModifier modifier)> forHits =
        new List<(StatType, HitCondition, StatModifier)>();

    public void Clear()
    {
        plain.Clear();
        forHits.Clear();
    }

    // Combines with the stat's other plain modifiers: flats add, percents multiply.
    public void Add(StatType stat, StatModifier modifier)
    {
        plain.TryGetValue(stat, out StatModifier current);
        plain[stat] = StatModifier.Combine(current, modifier);
    }

    public void AddForHits(StatType stat, HitCondition condition, StatModifier modifier) =>
        forHits.Add((stat, condition, modifier));

    public StatModifier Get(StatType stat)
    {
        plain.TryGetValue(stat, out StatModifier modifier);
        return modifier;
    }

    // Fills result with the stat's modifiers that have a hit condition.
    public void CollectForHits(StatType stat, List<(HitCondition condition, StatModifier modifier)> result)
    {
        result.Clear();
        foreach (var entry in forHits)
            if (entry.stat == stat)
                result.Add((entry.condition, entry.modifier));
    }
}

public interface IStat
{
    void Initialize();
    void Recalculate(StatModifiers modifiers);
}

[Serializable]
public abstract class StatBase<T> : IStat
{
    private StatType type;

    [SerializeField, ReadOnly] protected T currentValue;

    public StatType Type => type;
    public T CurrentValue => currentValue;

    protected StatBase() { }

    protected StatBase(StatType type)
    {
        this.type = type;
    }

    public abstract void Initialize();
    public abstract void Recalculate(StatModifiers modifiers);

    protected StatModifier GetModifier(StatModifiers modifiers) => type == StatType.None ? default : modifiers.Get(type);
}

[Serializable]
public abstract class FloatStat : StatBase<float>
{
    [SerializeField] protected float baseValue;
    [SerializeField] protected float minValue;

    protected FloatStat() { }

    protected FloatStat(StatType type, float baseValue, float minValue) : base(type)
    {
        this.baseValue = baseValue;
        this.minValue = minValue;
    }

    public float BaseValue => baseValue;
    public float MinValue => minValue;

    public static implicit operator float(FloatStat stat)
    {
        return stat != null ? stat.CurrentValue : 0f;
    }

    protected float CalculateModifiedValue(StatModifiers modifiers) => GetModifier(modifiers).ApplyTo(baseValue, minValue);
}

// minValue is the floor for MaxValue only. CurrentValue always stays within 0..MaxValue.
[Serializable]
public sealed class ResourceStat : FloatStat
{
    [NonSerialized] private float maxValue;

    public ResourceStat() { baseValue = 1f; }

    public ResourceStat(StatType type, float baseValue, float minValue) : base(type, baseValue, minValue) { }

    // A new stat with the same type, base, and minimum, without modifiers until it's recalculated.
    public ResourceStat Copy() => new ResourceStat(Type, BaseValue, MinValue);

    public float MaxValue => maxValue;
    // Current/max, or 0 when the max is 0 (e.g. cut by -100%), so callers never divide by 0.
    public float Fraction => maxValue > 0f ? currentValue / maxValue : 0f;

    public override void Initialize()
    {
        maxValue = Mathf.Max(minValue, baseValue);
        currentValue = maxValue;
    }

    // Keeps the current/max ratio, so a ship at half health stays at half when its max changes.
    public override void Recalculate(StatModifiers modifiers)
    {
        float ratio = maxValue > 0f ? currentValue / maxValue : 0f;

        maxValue = CalculateModifiedValue(modifiers);
        currentValue = Mathf.Clamp(maxValue * ratio, 0f, maxValue);
    }

    public void ResetToMax()
    {
        currentValue = maxValue;
    }

    public void AddCurrent(float value)
    {
        currentValue = Mathf.Clamp(currentValue + value, 0f, maxValue);
    }

    // Sets the current value to this share of the max, as Fraction reads it.
    public void SetFraction(float share)
    {
        currentValue = Mathf.Clamp01(share) * maxValue;
    }

    // Returns true only on the call that reaches 0.
    public bool Tick(float delta)
    {
        if (currentValue <= 0f)
            return false;

        Consume(delta);
        return currentValue <= 0f;
    }

    // Takes value × multiplier × taken and returns the part of value left over once it runs out. multiplier is how
    // fast it drains: a cooldown's time scale, or a hit's damage type for shields or hull. 0 or less takes nothing and
    // returns all of value, which is how a shield bypass skips shields. taken is the share of a hit a resource takes
    // (resistances), kept apart so that a full resistance absorbs the hit instead of skipping the resource.
    public float Consume(float value, float multiplier = 1f, float taken = 1f)
    {
        if (multiplier <= 0f || currentValue <= 0f) return value;
        multiplier *= taken;

        if (currentValue >= value * multiplier)
        {
            currentValue -= value * multiplier;
            return 0f;
        }

        float leftover = value - currentValue / multiplier;
        currentValue = 0f;
        return leftover;
    }
}

[Serializable]
public sealed class ScalarStat : FloatStat
{
    [NonSerialized] private StatModifier modifier;

    public ScalarStat() { }

    public ScalarStat(StatType type, float baseValue, float minValue) : base(type, baseValue, minValue) { }

    // A new stat with the same type, base, and minimum, without modifiers until it's recalculated.
    public ScalarStat Copy() => new ScalarStat(Type, BaseValue, MinValue);

    public override void Initialize()
    {
        currentValue = Mathf.Max(minValue, baseValue);
    }

    public override void Recalculate(StatModifiers modifiers)
    {
        modifier = GetModifier(modifiers);
        currentValue = modifier.ApplyTo(baseValue, minValue);
    }

    // The value with extra added to the base, under the same modifiers: a base that depends on something else, such
    // as Crushing Weight's share of the ship's own max hull in its ram damage.
    public float WithBase(float extra) => modifier.ApplyTo(baseValue + extra, minValue);
}

// A scalar read per hit, such as damage taken: modifiers with a hit condition count only for the hits that meet it.
// Unlike FloatStat it doesn't convert to float, so a caller can't leave the hit out by accident. CurrentValue (the
// inspector's) counts only the modifiers without a condition.
[Serializable]
public sealed class HitStat : StatBase<float>
{
    [SerializeField] private float baseValue;
    [SerializeField] private float minValue;
    [NonSerialized] private StatModifier modifier;
    [NonSerialized] private List<(HitCondition condition, StatModifier modifier)> forHits;

    public HitStat() { }

    public HitStat(StatType type, float baseValue, float minValue) : base(type)
    {
        this.baseValue = baseValue;
        this.minValue = minValue;
    }

    public override void Initialize()
    {
        currentValue = Mathf.Max(minValue, baseValue);
    }

    public override void Recalculate(StatModifiers modifiers)
    {
        modifier = GetModifier(modifiers);
        currentValue = modifier.ApplyTo(baseValue, minValue);
        forHits ??= new List<(HitCondition, StatModifier)>();
        modifiers.CollectForHits(Type, forHits);
    }

    // The value for this hit: the stat's modifiers plus those whose hit condition it meets. The owner is the ship
    // the stat belongs to.
    public float Against(in Hit hit, Ship owner)
    {
        if (forHits == null)
            return currentValue;

        StatModifier total = modifier;
        foreach (var (condition, hitModifier) in forHits)
            if (condition.Holds(hit, owner))
                total = StatModifier.Combine(total, hitModifier);
        return total.ApplyTo(baseValue, minValue);
    }
}

[Serializable]
public sealed class BoolStat : StatBase<bool>
{
    [SerializeField] private bool baseValue;

    public BoolStat() { }

    public BoolStat(StatType type, bool baseValue) : base(type)
    {
        this.baseValue = baseValue;
    }

    public bool BaseValue => baseValue;

    public static implicit operator bool(BoolStat stat)
    {
        return stat != null && stat.CurrentValue;
    }

    public override void Initialize()
    {
        currentValue = baseValue;
    }

    public override void Recalculate(StatModifiers modifiers)
    {
        StatModifier modifier = GetModifier(modifiers);
        currentValue = modifier.Flat > 0f ? true : (modifier.Flat < 0f ? false : baseValue);
    }
}