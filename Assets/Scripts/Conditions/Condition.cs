using System;

// Whether a stat modifier applies; a modifier without one always does. Conditions are shared asset data, so they
// read state and never store it.
[Serializable]
public abstract class Condition {}

// Checked only when a hit lands, against that hit. Only a HitStat can use a modifier with one. The owner is the ship
// whose stat is being resolved: the target for a resistance, the attacker for lifesteal.
[Serializable]
public abstract class HitCondition : Condition
{
    public abstract bool Holds(in Hit hit, Ship owner);
}

// Checked against the ship that has the effect: when its effects are recalculated, and every frame by EffectManager,
// which recalculates when it flips. A modifier with one works on any stat.
[Serializable]
public abstract class ShipCondition : Condition
{
    public abstract bool Holds(Ship ship);
}

// A ship condition that tracks events the ship counts (kills, hull hits), so a reaction can run once per event.
[Serializable]
public abstract class EventCondition : ShipCondition
{
    // How many of its events the ship has had so far.
    public abstract int Count(Ship ship);
}
