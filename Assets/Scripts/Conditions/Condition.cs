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
    // How much the modifier counts for this hit: 0 when the condition doesn't hold, 1 when it does, or an amount
    // (units of distance, enemies hit before, the share of hull missing).
    public abstract float Amount(Attack attack, IHittable target);

    public bool Holds(Attack attack, IHittable target) => Amount(attack, target) > 0f;
}

// A hit condition that reads only the attack as it's fired (the attacker, how fast it flew, where a blast went off),
// never the target, so its modifier is worked out once when the attack is made (ScalarStat.FiredBy; user: "things that
// are on-shot are precomputed, things that are on-hit stay as conditions").
[Serializable]
public abstract class ShotCondition : HitCondition
{
    public abstract float Amount(Attack attack);

    public sealed override float Amount(Attack attack, IHittable target) => Amount(attack);
}

// A hit condition about where the hit comes from: distances, from behind. Lingering damage (damage over time, hazard
// zones) has no place it comes from (user: "a tick of fire dot doesnt have a source location"), so it never counts.
[Serializable]
public abstract class PositionCondition : HitCondition
{
    protected abstract float AmountFrom(Attack attack, IHittable target);

    public sealed override float Amount(Attack attack, IHittable target) =>
        attack.Lingering ? 0f : AmountFrom(attack, target);
}

// Checked against the ship that has the effect: when its effects are recalculated, and every frame by EffectManager,
// which recalculates when it flips. A modifier with one works on any stat.
[Serializable]
public abstract class ShipCondition : Condition
{
    public abstract bool Holds(Ship ship);

    // The same for a trigger, whose module's upgrades may change the condition's numbers (StreakCondition).
    public virtual bool Holds(Ship ship, ModuleBase module) => Holds(ship);
}

// A ship condition that tracks events the ship counts (kills, hull hits), so a trigger can fire once per event.
[Serializable]
public abstract class EventCondition : ShipCondition
{
    // How many of its events the ship has had so far.
    public abstract int Count(Ship ship);
}
