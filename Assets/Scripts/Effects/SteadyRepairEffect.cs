using System;
using UnityEngine;

// Repairs its ship all the time, even under fire, and faster the more hurt it is (Repair Nanites): an amount per second
// at full hull, up to a few times that close to 0. Shields the same way, by what they're missing (Shield Nanites, which
// leave the hull alone). The amounts are the same on every ship, since enemies deal every ship the same damage. The
// module that hands it out makes it faster: its HP Regen modifiers for the hull, its Shield Regen modifiers for the
// shields, its Time Scale for both.
[Serializable]
public class SteadyRepairEffect : Effect
{
    [Tooltip("Hull per second while it's full. 0 leaves the hull alone, unless an upgrade adds to it (Idle Nanites).")]
    [SerializeField, Min(0f)] private float hull = 1f;
    [Tooltip("Shields per second while they're full.")]
    [SerializeField, Min(0f)] private float shields;
    [Tooltip("How many times as fast it is close to 0.")]
    [SerializeField, Min(1f)] private float whenEmpty = 3f;

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private Ship ship;
    [NonSerialized] private float lastWorked;

    // Nothing is left for it to repair (Spare Parts).
    public bool IsIdle { get; private set; }
    // It's repairing: neither idle nor stopped (Gunsmiths). A moment's break doesn't count, since moving on from full
    // shields to the hull (Idle Nanites) can take a frame.
    public bool IsWorking => Time.time - lastWorked <= 0.25f;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        lastWorked = float.NegativeInfinity;
    }

    public override bool Update(float delta)
    {
        ShipCoreModule core = ship.CoreModule;
        float hullPercent = PercentPerSecond(StatType.HPRegen, hull, core.HealthFraction, core.MaxHealth);
        // Offline shields (Disrupted) don't recharge.
        float shieldsPercent = core.ShieldsOffline
            ? 0f : PercentPerSecond(StatType.ShieldRegen, shields, core.ShieldFraction, core.MaxShields);
        float speed = module.Resolve(StatType.TimeScale, 1f);
        IsIdle = hullPercent <= 0f && shieldsPercent <= 0f;
        if (!IsIdle && speed > 0f)
        {
            lastWorked = Time.time;
            core.Repair(hullPercent * speed * delta, shieldsPercent * speed * delta);
        }
        return base.Update(delta);
    }

    // Before the Time Scale, as the percent of the max that the core repairs by. Nothing to do for a full or missing part.
    private float PercentPerSecond(StatType stat, float amount, float share, float max) =>
        share >= 1f || max <= 0f ? 0f : module.Resolve(stat, amount * Mathf.Lerp(whenEmpty, 1f, share)) / max * 100f;
}
