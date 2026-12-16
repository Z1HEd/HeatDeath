using System;

// Whether a stat modifier applies; a modifier without one always does. Conditions are shared asset data, so they
// read state and never store it.
[Serializable]
public abstract class Condition {}

// Checked only when a hit lands, against the attack and its target (Assets/Scripts/Conditions/HitConditions.cs). Only
// a stat read per hit (ScalarStat.For) counts a modifier with one.
[Serializable]
public abstract class HitCondition : Condition
{
    // The steps a stat read for a hit goes through, in order (ScalarStat.For). Each adds its flats to the value so
    // far, then multiplies it by its percents. Most modifiers are in the first. True damage, a percent of something
    // (PercentOfCondition), comes after every multiplier, so nothing modifies it (user).
    public const int FirstStep = 0;
    public const int TrueDamageStep = 1;
    public const int LastStep = TrueDamageStep;

    // How much the modifier counts for this hit: 0 when the condition doesn't hold, 1 when it does, or an amount
    // (units of distance, enemies hit before, the share of hull missing).
    public abstract float Amount(Attack attack, IHittable target);

    // The step its modifier belongs to.
    public virtual int Step => FirstStep;

    public bool Holds(Attack attack, IHittable target) => Amount(attack, target) > 0f;
}

// Checked against the ship that has the effect: when its effects are recalculated, and every frame by EffectManager,
// which recalculates when it flips. A modifier with one works on any stat.
[Serializable]
public abstract class ShipCondition : Condition
{
    public abstract bool Holds(Ship ship);
}

// A ship condition that tracks events the ship counts (kills, hull hits), so a trigger can fire once per event.
[Serializable]
public abstract class EventCondition : ShipCondition
{
    // How many of its events the ship has had so far.
    public abstract int Count(Ship ship);
}
