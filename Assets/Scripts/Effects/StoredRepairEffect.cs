using System;
using System.Linq;
using UnityEngine;

// Builds up a repair while the ship's steady repair (SteadyRepairEffect) has nothing left to do, and uses all of it once
// the hull falls below a share of its max (Spare Parts).
[Serializable]
public class StoredRepairEffect : Effect
{
    [Tooltip("The most it stores, in percent of max hull.")]
    [SerializeField, Min(0f)] private float maxStored = 10f;
    [Tooltip("Percent of max hull stored per second while the steady repair is idle.")]
    [SerializeField, Min(0f)] private float perSecond = 1f;
    [Tooltip("Share of max hull: 0.5 uses it below 50%.")]
    [SerializeField, Range(0f, 1f)] private float usedBelow = 0.5f;

    [NonSerialized] private Ship ship;
    [NonSerialized] private float stored;

    // The repair it holds now, in percent of max hull.
    public float Stored => stored;

    public override void ApplyToShip(Ship target) => ship = target;

    public override bool Update(float delta)
    {
        ShipCoreModule core = ship.CoreModule;
        if (ship.EffectManager.Running<SteadyRepairEffect>().Any(repair => repair.IsIdle))
            stored = Mathf.Min(stored + perSecond * delta, maxStored);
        if (core.HealthFraction < usedBelow && stored > 0f && !ship.IsDead)
        {
            core.Repair(stored, 0f);
            stored = 0f;
        }
        return base.Update(delta);
    }

    // By how much it stores, so EffectManager replaces the copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not StoredRepairEffect o || maxStored >= o.maxStored;

    protected override Effect Stacked(float times)
    {
        var copy = (StoredRepairEffect)base.Stacked(times);
        copy.maxStored = maxStored * StrengthTimes(times);
        return copy;
    }
}
