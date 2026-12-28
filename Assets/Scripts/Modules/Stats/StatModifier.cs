using System;
using UnityEngine;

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

// A modifier that counts for each hit as much as its condition says: not at all, fully, or an amount (per unit of
// distance, per enemy hit before). Without a condition it always counts fully (true damage of a fixed amount).
public readonly struct HitModifier
{
    // The steps a stat read for a hit goes through, in order (ScalarStat.For). Each adds its flats to the value so far,
    // then multiplies it by its percents. True damage comes after every multiplier, so nothing modifies it (user).
    public const int FirstStep = 0;
    public const int TrueDamageStep = 1;
    public const int LastStep = TrueDamageStep;

    public readonly HitCondition Condition;
    public readonly StatModifier Modifier;
    // True damage: its Flat is added in the last step, after every multiplier. Fixed or a percent of something alike
    // (user: both kinds "should have that switch").
    public readonly bool TrueDamage;

    public HitModifier(HitCondition condition, StatModifier modifier, bool trueDamage = false)
    {
        Condition = condition;
        Modifier = modifier;
        TrueDamage = trueDamage;
    }

    public int Step => TrueDamage ? TrueDamageStep : FirstStep;

    // How much it counts for this hit.
    public StatModifier For(Attack attack, IHittable target) =>
        Condition != null ? Modifier * Condition.Amount(attack, target) : Modifier;
}
