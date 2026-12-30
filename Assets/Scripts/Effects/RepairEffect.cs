using System;
using UnityEngine;

// Instant: restores shares of max hull and shields at once (Recycler: each kill repairs a little). The module that
// hands it out raises them with its RepairHull and RepairShields modifiers. Or shares of what the ship just lost
// (Rewind).
[Serializable]
public class RepairEffect : Effect
{
    [Tooltip("Percent of max hull restored.")]
    [SerializeField, Min(0f)] private float hull;
    [Tooltip("Percent of max shields restored.")]
    [SerializeField, Min(0f)] private float shields;
    [Tooltip("For an on-hit effect: repairs the ship that handed it out, not the enemy it lands on (Chain Repairs).")]
    [SerializeField] private bool repairsGiver;
    [Tooltip("Above 0, the percents are of the damage the hull and the shields took in the last this many seconds " +
             "(up to 30), instead of their max.")]
    [SerializeField, Range(0f, 30f)] private float damageWithin;

    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        Ship repaired = repairsGiver ? (module != null ? module.Ship : null) : ship;
        if (repaired == null || repaired.IsDead)
            return;
        float hullPercent = Resolve(StatType.RepairHull, hull), shieldPercent = Resolve(StatType.RepairShields, shields);
        if (damageWithin <= 0f)
        {
            repaired.CoreModule.Repair(hullPercent, shieldPercent);
            return;
        }

        float hullLost = 0f, shieldsLost = 0f;
        foreach (var (_, damage) in repaired.DamageWithin(damageWithin))
        {
            hullLost += damage.Hull;
            shieldsLost += damage.Shields;
        }
        repaired.CoreModule.RepairAmounts(hullLost * hullPercent / 100f, shieldsLost * shieldPercent / 100f);
    }

    private float Resolve(StatType stat, float value) => module != null ? module.Resolve(stat, value) : value;

    // Hull first, then shields, so EffectManager.SetEffects replaces an upgrade's copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not RepairEffect o || (hull != o.hull ? hull > o.hull : shields >= o.shields);

    protected override Effect Stacked(float times)
    {
        var copy = (RepairEffect)base.Stacked(times);
        copy.hull = hull * StrengthTimes(times);
        copy.shields = shields * StrengthTimes(times);
        return copy;
    }
}
