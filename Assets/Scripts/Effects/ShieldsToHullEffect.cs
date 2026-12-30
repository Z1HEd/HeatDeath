using System;
using UnityEngine;

// Turns a ship's shields into hull (Scrapped Shields). Its max hull grows by a percent of its max shields, and whatever
// recharges the shields repairs the hull instead: the moment the core gains shields, from any source, they move on to
// the hull, so nothing ever finds them up. The core keeps its max shields, since a recharge is a share of them.
[Serializable]
public class ShieldsToHullEffect : Effect
{
    [Tooltip("Percent of the max shields that's added to max hull, before the hull's own percents.")]
    [SerializeField, Min(0f)] private float percent = 150f;

    [NonSerialized] private Ship ship;
    // The max shields the hull has grown by so far.
    [NonSerialized] private float countedShields;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        ship.CoreModule.OnHPShieldsChanged += MoveToHull;
        MoveToHull();
    }

    public override void RemoveFromShip(Ship target) => target.CoreModule.OnHPShieldsChanged -= MoveToHull;

    private void MoveToHull()
    {
        ShipCoreModule core = ship.CoreModule;
        if (core.CurrentShields > 0f)
            core.SetShares(core.HealthFraction + core.CurrentShields / core.MaxHealth, 0f);
    }

    public override bool IsApplicableTo(ModuleDefinition definition) => true;

    public override void ApplyToModule(ModuleBase module)
    {
        if (module != ship.CoreModule)
            return;
        countedShields = ship.MaxShields;
        module.AddModifier(StatType.Health, new StatModifier(countedShields * percent / 100f, 0f));
    }

    // Something changed the max shields since, so the hull has to follow.
    public override bool ConditionChanged(Ship target) => target.MaxShields != countedShields;

    // By its percent, so EffectManager replaces the copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not ShieldsToHullEffect o || percent >= o.percent;

    protected override Effect Stacked(float times)
    {
        var copy = (ShieldsToHullEffect)base.Stacked(times);
        copy.percent = percent * StrengthTimes(times);
        return copy;
    }
}
