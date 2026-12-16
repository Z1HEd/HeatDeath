using System;
using UnityEngine;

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
