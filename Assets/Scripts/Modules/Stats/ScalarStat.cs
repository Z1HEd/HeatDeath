using System;
using UnityEngine;

// A number, read as it is (CurrentValue) or for one hit (For), which also counts the modifiers with a hit condition.
// Only stats read per hit (damage, damage taken; ModuleBase.PerHitStats) get such modifiers.
[Serializable]
public sealed class ScalarStat : FloatStat
{
    [NonSerialized] private StatModifier modifier;
    // Modifiers with a hit condition, or null for none. A new array on every recalculation, never changed, so a
    // resolved copy can share it.
    [NonSerialized] private HitModifier[] forHits;
    // The resolved copy handed out since the last recalculation, so attacks made meanwhile share one.
    [NonSerialized] private ScalarStat resolved;

    public ScalarStat() { }

    public ScalarStat(StatType type, float baseValue, float minValue) : base(type, baseValue, minValue) { }

    // A stat that is always this value: a typeless hit's 1x.
    public static ScalarStat Fixed(float value)
    {
        var stat = new ScalarStat(StatType.None, value, value);
        stat.Initialize();
        return stat;
    }

    // A stat that is only true damage: this amount on each hit, times the condition's amount, which belongs to the
    // true damage step (HitCondition.TrueDamageStep). A fixed amount with TrueDamageCondition (reflected damage), or a
    // percent of something with a PercentOfCondition (damage over time: a percent of the target's max hull).
    public static ScalarStat TrueDamage(HitCondition condition, float amount)
    {
        ScalarStat stat = Fixed(0f);
        stat.forHits = new[] { new HitModifier(condition, new StatModifier(amount, 0f)) };
        return stat;
    }

    // A new stat with the same type, base, and minimum, without modifiers until it's recalculated.
    public ScalarStat Copy() => new ScalarStat(Type, BaseValue, MinValue);

    // The stat as it is now, for an attack to carry. What can be worked out when it's fired is: every modifier, ship
    // conditions as they hold now (the attacker's state counts when it fires). Modifiers with a hit condition need the
    // target, so they're kept and counted for each hit (For). The copy doesn't change when this stat recalculates.
    public ScalarStat Resolved()
    {
        if (resolved == null)
        {
            resolved = Copy();
            resolved.modifier = modifier;
            resolved.forHits = forHits;
            resolved.currentValue = currentValue;
        }
        return resolved;
    }

    public override void Initialize()
    {
        currentValue = Mathf.Max(minValue, baseValue);
        modifier = default;
        forHits = null;
        resolved = null;
    }

    public override void Recalculate(StatModifiers modifiers)
    {
        modifier = GetModifier(modifiers);
        currentValue = modifier.ApplyTo(baseValue, minValue);
        forHits = Type == StatType.None ? null : modifiers.ForHits(Type);
        resolved = null;
    }

    // The value for this hit, step by step (HitCondition.Step): each step adds its flats to the value so far, then
    // multiplies it by its percents. The first starts from the base value and holds the plain modifiers too. A
    // modifier with a hit condition counts times its condition's amount for the hit (0 when it doesn't hold).
    public float For(Attack attack, IHittable target) => For(attack, target, out float addedLater) + addedLater;

    // The same in two parts: the first step's value, returned, and what the later steps add to it. Damage lands them
    // apart, since the target's numbers apply to the first part only and the rest is true damage
    // (ShipCoreModule.ApplyDamage).
    public float For(Attack attack, IHittable target, out float addedLater)
    {
        addedLater = 0f;
        if (forHits == null)
            return currentValue;

        float first = ApplyStep(attack, target, HitCondition.FirstStep, baseValue);
        float value = first;
        for (int step = HitCondition.FirstStep + 1; step <= HitCondition.LastStep; step++)
            value = ApplyStep(attack, target, step, value);
        addedLater = value - first;
        return first;
    }

    // One step: (the value so far + its flats) × its percents, never below the stat's minimum.
    private float ApplyStep(Attack attack, IHittable target, int step, float value)
    {
        StatModifier total = step == HitCondition.FirstStep ? modifier : default;
        foreach (HitModifier hitModifier in forHits)
            if (hitModifier.Condition.Step == step)
                total = StatModifier.Combine(total,
                    hitModifier.Modifier * hitModifier.Condition.Amount(attack, target));
        return total.ApplyTo(value, minValue);
    }
}
