using System;
using UnityEngine;

// Deals part of each hit its ship takes back to the attacker, as true damage without knockback (user): Spiked Armor for
// the hull, Strike Back for the shields. An invincible ship takes nothing, so nothing goes back. Several of these on one
// ship each deal their own part.
[Serializable]
public class ReflectDamageEffect : Effect
{
    [Tooltip("Percent of the damage the hull takes.")]
    [SerializeField, Min(0f)] private float hullPercent;
    [Tooltip("Percent of the damage the shields take.")]
    [SerializeField, Min(0f)] private float shieldPercent;
    [Tooltip("Percent of the ship's own max hull, for each hit that damages the hull (Massive Spikes).")]
    [SerializeField, Min(0f)] private float maxHullPercent;

    // Set while reflected damage lands. It isn't reflected again, or two ships would pass it back and forth.
    private static bool reflecting;

    [NonSerialized] private ModuleDefinition source;
    [NonSerialized] private Ship ship;

    public override void OnEmittedBy(ModuleBase module) => source = module.ModuleDefinition;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        ship.CoreModule.OnDamageTaken += Reflect;
    }

    public override void RemoveFromShip(Ship target) => target.CoreModule.OnDamageTaken -= Reflect;

    // Only hits, not ticks of lingering damage (user, 2026-12-28).
    private void Reflect(DamageTaken taken)
    {
        Ship attacker = taken.Attacker;
        if (reflecting || taken.Lingering || attacker == null || attacker == ship || attacker.IsDead)
            return;

        float damage = (taken.Hull * hullPercent + taken.Shields * shieldPercent) / 100f;
        if (taken.Hull > 0f)
            damage += ship.MaxHull * maxHullPercent / 100f;
        if (damage <= 0f)
            return;

        reflecting = true;
        try { attacker.TakeHit(Attack.TrueDamage(damage, source, ship, ship.transform.position)); }
        finally { reflecting = false; }
    }

    // By its percents, so EffectManager replaces the copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not ReflectDamageEffect o
        || hullPercent + shieldPercent + maxHullPercent >= o.hullPercent + o.shieldPercent + o.maxHullPercent;

    protected override Effect Stacked(float times)
    {
        var copy = (ReflectDamageEffect)base.Stacked(times);
        float strength = StrengthTimes(times);
        copy.hullPercent = hullPercent * strength;
        copy.shieldPercent = shieldPercent * strength;
        copy.maxHullPercent = maxHullPercent * strength;
        return copy;
    }
}
