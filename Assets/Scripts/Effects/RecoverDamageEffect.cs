using System;
using System.Collections.Generic;
using UnityEngine;

// Gives part of each hit's damage back over the next seconds: to the hull what the hull lost (Quick Patch), to the
// shields what they lost (Shield Patch). Every hit is given back on its own, side by side with the others.
[Serializable]
public class RecoverDamageEffect : Effect
{
    [Tooltip("Percent of the damage the hull takes.")]
    [SerializeField, Min(0f)] private float hullPercent;
    [Tooltip("Percent of the damage the shields take.")]
    [SerializeField, Min(0f)] private float shieldPercent;
    [Tooltip("How long it takes to give back one hit.")]
    [SerializeField, Min(0.1f)] private float seconds = 5f;

    [NonSerialized] private Ship ship;
    // The hits it's still giving back, the oldest first: percents of max hull and shields per second, and until when.
    [NonSerialized] private Queue<(float hull, float shields, float until)> hits;

    // What it will still give back to the hull, in percent of the max.
    public float HullToCome
    {
        get
        {
            float percent = 0f;
            foreach (var hit in hits)
                percent += hit.hull * Mathf.Max(hit.until - Time.time, 0f);
            return percent;
        }
    }

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        hits = new Queue<(float, float, float)>();
        ship.CoreModule.OnDamageTaken += Remember;
    }

    public override void RemoveFromShip(Ship target) => target.CoreModule.OnDamageTaken -= Remember;

    // Only hits, not ticks of lingering damage, as with damage that's dealt back (user, 2026-12-28).
    private void Remember(DamageTaken taken)
    {
        if (taken.Lingering)
            return;
        float hull = PercentPerSecond(taken.Hull, ship.MaxHull, hullPercent);
        float shields = PercentPerSecond(taken.Shields, ship.MaxShields, shieldPercent);
        if (hull > 0f || shields > 0f)
            hits.Enqueue((hull, shields, Time.time + seconds));
    }

    // What the core repairs by: a percent of the max.
    private float PercentPerSecond(float lost, float max, float percent) => max > 0f ? lost / max * percent / seconds : 0f;

    public override bool Update(float delta)
    {
        while (hits.Count > 0 && hits.Peek().until <= Time.time)
            hits.Dequeue();

        float hull = 0f, shields = 0f;
        foreach (var hit in hits)
        {
            hull += hit.hull;
            shields += hit.shields;
        }
        if (hits.Count > 0)
            ship.CoreModule.Repair(hull * delta, shields * delta);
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
