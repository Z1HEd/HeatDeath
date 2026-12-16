using System;
using UnityEngine;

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
