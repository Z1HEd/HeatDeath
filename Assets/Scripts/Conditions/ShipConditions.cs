using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Shields absorb hits: some are left, and they aren't offline (Disrupted). Each time broken shields come back is an
// event (Jump Start).
[Serializable]
public class ShieldsUpCondition : EventCondition
{
    public override bool Holds(Ship ship) => ship.CoreModule.ActiveShields > 0f;

    // They came back after every break, except the last one while none are left.
    public override int Count(Ship ship)
    {
        int breaks = ship.CoreModule.ShieldBreakCount;
        return ship.CoreModule.CurrentShields > 0f ? breaks : Mathf.Max(breaks - 1, 0);
    }
}

// No shields absorb hits: none are left, they're offline, or the ship has none (Bulwark). Each break is an event, and
// what "when your shields break" needs: a trigger that only watches for it to start would miss shields that a trickle
// or a repair brings back within the same frame, and fires for shields that merely go offline.
[Serializable]
public class ShieldsDownCondition : EventCondition
{
    public override bool Holds(Ship ship) => ship.CoreModule.ActiveShields <= 0f;
    public override int Count(Ship ship) => ship.CoreModule.ShieldBreakCount;
}

// Shields are up and full (Full Block).
[Serializable]
public class ShieldsFullCondition : ShipCondition
{
    public override bool Holds(Ship ship) => ship.MaxShields > 0f && ship.Shields >= ship.MaxShields;
}

[Serializable]
public class HullBelowCondition : ShipCondition
{
    [Tooltip("Share of max hull: 0.3 holds below 30%.")]
    [SerializeField, Range(0f, 1f)] private float share = 0.3f;

    public override bool Holds(Ship ship) => ship.CoreModule.HealthFraction < share;
}

// Never on a ship without shields (Bulwark).
[Serializable]
public class ShieldsBelowCondition : ShipCondition
{
    [Tooltip("Share of max shields: 0.5 holds below 50%.")]
    [SerializeField, Range(0f, 1f)] private float share = 0.5f;

    public override bool Holds(Ship ship) => ship.MaxShields > 0f && ship.CoreModule.ShieldFraction < share;
}

// The ship's steady repair (SteadyRepairEffect) is at work (Nanite Growth).
[Serializable]
public class RepairingCondition : ShipCondition
{
    [Tooltip("Holds while it isn't at work instead: nothing left to repair, or stopped.")]
    [SerializeField] private bool inverted;

    public override bool Holds(Ship ship) =>
        ship.EffectManager.Running<SteadyRepairEffect>().Any(repair => repair.IsWorking) != inverted;
}

// The player's ability is running (Overdrive, invincibility, Ghost). Enemies have none. Each use is an event, for
// triggers on abilities that act at once too (Thunder's EMP, over within a frame).
[Serializable]
public class AbilityActiveCondition : EventCondition
{
    public override bool Holds(Ship ship) => ship is Player player && player.Ability != null && player.Ability.IsActive;
    public override int Count(Ship ship) =>
        ship is Player player && player.Ability != null ? player.Ability.EventCount(ModuleEvent.Own) : 0;
}

// The player's ability was used and recharges, once it has ended (Cooldown Repairs). Never on Yamato, whose ability
// has no cooldown.
[Serializable]
public class AbilityRechargingCondition : ShipCondition
{
    public override bool Holds(Ship ship) =>
        ship is Player player && player.Ability != null && player.Ability.CooldownLeft > 0f;
}

// The player gained a level: only an event, for triggers on every level (Refit).
[Serializable]
public class LevelGainedCondition : EventCondition
{
    public override bool Holds(Ship ship) => false;
    public override int Count(Ship ship) => GameController.Instance != null ? GameController.Instance.CurrentLevel : 0;
}

// The ship killed something within the last few seconds: any hit it dealt, damage over time included. Each kill is
// an event, for triggers on every kill.
[Serializable]
public class KilledRecentlyCondition : EventCondition
{
    [SerializeField, Min(0f)] private float seconds = 3f;

    public override bool Holds(Ship ship) => Time.time - ship.LastKillTime <= seconds;
    public override int Count(Ship ship) => ship.KillCount;
}

// The ship destroyed an enemy of this rank within the last few seconds (Big Catch: a boss, a miniboss).
[Serializable]
public class KilledRankCondition : ShipCondition
{
    [SerializeField] private ShipRank rank = ShipRank.Boss;
    [Tooltip("Up to 30: ships remember no longer.")]
    [SerializeField, Range(0f, 30f)] private float seconds = 4f;

    public override bool Holds(Ship ship) => ship.KillsWithin(seconds, rank) > 0;
}

// Enough of something within a few seconds. On a trigger, both numbers go through its module's modifiers: Trigger
// Count for how many (Short Fuse), and Lifetime for how long each one counts (Long Streak).
[Serializable]
public abstract class StreakCondition : ShipCondition
{
    [SerializeField, Min(1)] private int count = 5;
    [Tooltip("Within this many seconds, up to 30: ships remember no longer.")]
    [SerializeField, Range(0f, 30f)] private float seconds = 4f;

    protected abstract int CountWithin(Ship ship, float seconds);

    public override bool Holds(Ship ship) => CountWithin(ship, seconds) >= count;

    public override bool Holds(Ship ship, ModuleBase module) =>
        module == null ? Holds(ship)
            : CountWithin(ship, module.Resolve(StatType.Lifetime, seconds))
              >= module.Resolve(StatType.TriggerCount, count, 1f);
}

// The ship killed enough within a few seconds.
[Serializable]
public class KillStreakCondition : StreakCondition
{
    protected override int CountWithin(Ship ship, float seconds) => ship.KillsWithin(seconds);
}

// The ship has existed for a while. With TriggerMode.WhileHolds and a cooldown, a timer: the trigger first fires this
// long after the ship appears, then every cooldown (an enemy's Overdrive, Cloak, or Jammer).
[Serializable]
public class AliveForCondition : ShipCondition
{
    [SerializeField, Min(0f)] private float seconds = 5f;

    public override bool Holds(Ship ship) => Time.time - ship.SpawnTime >= seconds;
}

// The ship took enough hits (any part) within a few seconds: under continuous fire.
[Serializable]
public class UnderFireCondition : StreakCondition
{
    protected override int CountWithin(Ship ship, float seconds) => ship.HitsWithin(seconds);
}

// The ship's burst thruster burst within the last few seconds (Bulwark's Burst Guard). Never on other thrusters.
[Serializable]
public class BurstedWithinCondition : ShipCondition
{
    [SerializeField, Min(0f)] private float seconds = 1f;

    public override bool Holds(Ship ship)
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module is BurstThrusterModule thruster && thruster != null)
                return Time.time - thruster.LastBurstTime <= seconds;
        return false;
    }
}

// The ship is in contact with a ship it rammed (a clinch).
[Serializable]
public class ClinchingCondition : ShipCondition
{
    public override bool Holds(Ship ship) => ship.IsClinching;
}

// The ship rammed another within the last moment (clinch hits don't count). Each ram is an event, for triggers on
// every ram (Juggernaut's chain rams).
[Serializable]
public class RammedCondition : EventCondition
{
    [Tooltip("How long a ram counts, for modifiers and triggers that check whether it holds.")]
    [SerializeField, Min(0f)] private float seconds = 0.25f;

    public override bool Holds(Ship ship) => Time.time - ship.LastRamTime <= seconds;
    public override int Count(Ship ship) => ship.RamCount;
}

// A module of the ship counted an event of this kind within the last moment (ModuleBase.RecordEvent): its own (each
// ship Shock Field hits, for Leech Field), a weapon's shots (Spin-Up Motor), or a weapon's kills (fire rate after
// kills). Every installed copy of the module counts (Yamato's).
[Serializable]
public class ModuleEventCondition : EventCondition
{
    [Tooltip("The module whose events count.")]
    [SerializeField] private ModuleDefinition module;
    [SerializeField] private ModuleEvent kind;
    [Tooltip("How long an event counts, for modifiers and triggers that check whether it holds.")]
    [SerializeField, Min(0f)] private float seconds = 0.25f;

    public override bool Holds(Ship ship)
    {
        foreach (ModuleBase instance in Installed(ship))
            if (Time.time - instance.LastEventTime(kind) <= seconds)
                return true;
        return false;
    }

    public override int Count(Ship ship)
    {
        int count = 0;
        foreach (ModuleBase instance in Installed(ship))
            count += instance.EventCount(kind);
        return count;
    }

    // Filled on each call, so checking every frame allocates nothing.
    private static readonly List<ModuleBase> installed = new List<ModuleBase>();

    private List<ModuleBase> Installed(Ship ship)
    {
        installed.Clear();
        if (ship.ModuleManager != null)
            ship.ModuleManager.FindInstances(module, installed);
        return installed;
    }
}

// The part of a ship a hit took damage from.
public enum DamagedPart
{
    Any = 0,     // Shields, hull, or both.
    Shields = 1,
    Hull = 2
}

// The ship took damage to this part within the last moment. Each such hit is an event, for triggers on every hit.
// Shields breaking is an event of ShieldsDownCondition.
[Serializable]
public class DamagedCondition : EventCondition
{
    [SerializeField] private DamagedPart part;
    [Tooltip("How long a hit counts, for modifiers and triggers that check whether it holds.")]
    [SerializeField, Min(0f)] private float seconds = 0.25f;

    public override bool Holds(Ship ship) => Time.time - ship.LastHitTime(part) <= seconds;
    public override int Count(Ship ship) => ship.HitCount(part);
}

// Only for a trigger another ship put on this one: that ship isn't phased out. It starts to hold as its phase ends
// (Phase Walker: enemies it flew through).
[Serializable]
public class GiverNotPhasedCondition : ShipCondition
{
    public override bool Holds(Ship ship) => false;

    // Never once the giver is gone, or its module was replaced (evolution).
    public override bool Holds(Ship ship, ModuleBase module) =>
        module != null && module.Ship != null && !module.Ship.IsGhost;
}

// One of the ship's weapons with these tags is stunned or jammed (WeaponModule.IsStunned). Stops an enemy's aim
// (TriggerEffect's interruptedBy).
[Serializable]
public class WeaponStunnedCondition : ShipCondition
{
    [Tooltip("Empty: any weapon.")]
    [SerializeField] private List<TagDefinition> weaponTags = new List<TagDefinition>();

    public override bool Holds(Ship ship)
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module is WeaponModule weapon && weapon != null && weapon.IsStunned
                && (weaponTags.Count == 0
                    || (weapon.ModuleDefinition != null && weapon.ModuleDefinition.MatchesAnyTag(weaponTags))))
                return true;
        return false;
    }
}
