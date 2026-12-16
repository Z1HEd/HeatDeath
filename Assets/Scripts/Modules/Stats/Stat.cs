using System;
using UnityEngine;

// What every stat shares: a type that effects target, recalculated from its module's modifiers. The kinds of stat are
// ResourceStat (a pool: hull, shields, a cooldown), ScalarStat (a number), and BoolStat (on or off).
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
