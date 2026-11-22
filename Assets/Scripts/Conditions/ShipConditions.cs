using System;
using UnityEngine;

// Shields absorb hits: some are left, and they aren't offline (Disrupted).
[Serializable]
public class ShieldsUpCondition : ShipCondition
{
    public override bool Holds(Ship ship) => ship.CoreModule.ActiveShields > 0f;
}

// No shields absorb hits: none are left, they're offline, or the ship has none (Bulwark).
[Serializable]
public class ShieldsDownCondition : ShipCondition
{
    public override bool Holds(Ship ship) => ship.CoreModule.ActiveShields <= 0f;
}

[Serializable]
public class HullBelowCondition : ShipCondition
{
    [Tooltip("Share of max hull: 0.3 holds below 30%.")]
    [SerializeField, Range(0f, 1f)] private float share = 0.3f;

    public override bool Holds(Ship ship) => ship.CoreModule.HealthFraction < share;
}

// The player's ability is running (Overdrive, invincibility, Ghost). Enemies have none.
[Serializable]
public class AbilityActiveCondition : ShipCondition
{
    public override bool Holds(Ship ship) => ship is Player player && player.Ability != null && player.Ability.IsActive;
}

// The ship killed something within the last few seconds: any hit it dealt, damage over time included. Each kill is
// an event, for reactions to every kill.
[Serializable]
public class KilledRecentlyCondition : EventCondition
{
    [SerializeField, Min(0f)] private float seconds = 3f;

    public override bool Holds(Ship ship) => Time.time - ship.LastKillTime <= seconds;
    public override int Count(Ship ship) => ship.KillCount;
}

// The ship killed enough within a few seconds.
[Serializable]
public class KillStreakCondition : ShipCondition
{
    [SerializeField, Min(1)] private int kills = 5;
    [SerializeField, Range(0f, 30f)] private float seconds = 4f;

    public override bool Holds(Ship ship) => ship.KillsWithin(seconds) >= kills;
}

// The part of a ship a hit took damage from.
public enum DamagedPart
{
    Any = 0,     // Shields, hull, or both.
    Shields = 1,
    Hull = 2
}

// The ship took damage to this part within the last moment. Each such hit is an event, for reactions to every hit.
// Shields broken is ShieldsDownCondition starting to hold.
[Serializable]
public class DamagedCondition : EventCondition
{
    [SerializeField] private DamagedPart part;
    [Tooltip("How long a hit counts, for modifiers and reactions that check whether it holds.")]
    [SerializeField, Min(0f)] private float seconds = 0.25f;

    public override bool Holds(Ship ship) => Time.time - ship.LastHitTime(part) <= seconds;
    public override int Count(Ship ship) => ship.HitCount(part);
}
