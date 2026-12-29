using System;
using UnityEngine;

// Shared Damage, on a locked ship (the Tether path): whatever damage it takes, from anything, every ship tethered to it
// takes a percent of too, as true damage. Nothing is taken off its own. Only what it really took counts, so a blow far
// over its last hull isn't shared whole. Give it the lock's duration.
[Serializable]
public class SharedDamageEffect : Effect
{
    [Tooltip("Percent of the shields and hull the locked ship loses that each tethered ship takes as well.")]
    [SerializeField, Min(0f)] private float percent = 20f;

    // Set while shared damage lands. It isn't shared on, or two locked ships tethered to each other (Chain Field) would
    // pass it back and forth.
    private static bool sharing;

    [NonSerialized] private ModuleDefinition source;
    [NonSerialized] private Ship attacker;
    [NonSerialized] private Ship carrier;

    public override void OnEmittedBy(ModuleBase module)
    {
        source = module.ModuleDefinition;
        attacker = module.Ship;
    }

    public override void ApplyToShip(Ship ship)
    {
        carrier = ship;
        ship.CoreModule.OnDamageTaken += Share;
    }

    public override void RemoveFromShip(Ship ship) => ship.CoreModule.OnDamageTaken -= Share;

    private void Share(DamageTaken taken)
    {
        float damage = (taken.Shields + taken.Hull) * percent / 100f;
        if (sharing || damage <= 0f)
            return;

        sharing = true;
        try
        {
            foreach (Ship tethered in Tether.HeldBy(carrier))
                tethered.TakeHit(Attack.TrueDamage(damage, source, attacker, carrier.transform.position));
        }
        finally
        {
            sharing = false;
        }
    }

    // By the percent, so EffectManager replaces the copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not SharedDamageEffect o || percent >= o.percent;

    protected override Effect Stacked(float times)
    {
        var copy = (SharedDamageEffect)base.Stacked(times);
        copy.percent = percent * StrengthTimes(times);
        return copy;
    }
}
