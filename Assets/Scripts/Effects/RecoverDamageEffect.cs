using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Gives part of each hit's damage back over the next seconds: to the hull what the hull lost (Quick Patch), to the
// shields what they lost (Shield Patch). Every hit is given back on its own, side by side with the others. The ship
// remembers the hits (Ship.DamageWithin).
[Serializable]
public class RecoverDamageEffect : Effect
{
    [Tooltip("Percent of the damage the hull takes.")]
    [SerializeField, Min(0f)] private float hullPercent;
    [Tooltip("Percent of the damage the shields take.")]
    [SerializeField, Min(0f)] private float shieldPercent;
    [Tooltip("How long it takes to give back one hit, up to 30: ships remember no longer.")]
    [SerializeField, Range(0.1f, 30f)] private float seconds = 5f;

    [NonSerialized] private Ship ship;

    // The hits it's still giving back. Not ticks of lingering damage, as with damage that's dealt back (user,
    // 2026-12-28).
    private IEnumerable<(float time, DamageTaken damage)> Hits =>
        ship.DamageWithin(seconds).Where(hit => !hit.damage.Lingering);

    // What it will still give back to the hull, in percent of the max.
    public float HullToCome =>
        Hits.Sum(hit => hit.damage.Hull * (hit.time + seconds - Time.time)) * hullPercent / seconds / ship.MaxHull;

    public override void ApplyToShip(Ship target) => ship = target;

    public override bool Update(float delta)
    {
        float hull = 0f, shields = 0f;
        foreach (var (_, damage) in Hits)
        {
            hull += damage.Hull;
            shields += damage.Shields;
        }
        if (hull + shields > 0f)
        {
            float share = delta / seconds / 100f;
            ship.CoreModule.RepairAmounts(hull * hullPercent * share, shields * shieldPercent * share);
        }
        return base.Update(delta);
    }

    // By its percents, so EffectManager replaces the copy when its stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not RecoverDamageEffect o || hullPercent + shieldPercent >= o.hullPercent + o.shieldPercent;

    protected override Effect Stacked(float times)
    {
        var copy = (RecoverDamageEffect)base.Stacked(times);
        copy.hullPercent = hullPercent * StrengthTimes(times);
        copy.shieldPercent = shieldPercent * StrengthTimes(times);
        return copy;
    }
}
