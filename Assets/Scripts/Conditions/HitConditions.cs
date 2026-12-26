using System;
using System.Collections.Generic;
using UnityEngine;

// Every condition checked against an attack and its target as it lands (see HitCondition). Distances are how far the
// attack flew to what it hits (Attack.DistanceTo): from where it was fired, each ricochet adding its stretch. Damage
// over time and hazard zones are fired from the target's own position, so they always count as close.

// Hits from a module with one of these tags: Explosive for explosive weapons, ShipCore for rams, Electrical. With All
// But, every hit except those (Static Charge: everything but the Tesla).
[Serializable]
public class SourceTagsCondition : HitCondition
{
    [SerializeField] private List<TagDefinition> tags = new List<TagDefinition>();
    [SerializeField] private bool allBut;

    public override float Amount(Attack attack, IHittable target) =>
        (attack.Source != null && attack.Source.MatchesAnyTag(tags)) != allBut ? 1f : 0f;
}

// Hits fired (or rams made) from within this distance of what they hit. On a resistance, that's damage from enemies
// close by when they fired.
[Serializable]
public class FiredWithinCondition : HitCondition
{
    [SerializeField] private float range = 3f;

    public override float Amount(Attack attack, IHittable target) =>
        attack.DistanceTo(target) <= range ? 1f : 0f;
}

// Hits fired from at least this distance of what they hit: on an on-hit set, long shots (Far Shot).
[Serializable]
public class FiredBeyondCondition : HitCondition
{
    [SerializeField] private float range = 6f;

    public override float Amount(Attack attack, IHittable target) =>
        attack.DistanceTo(target) >= range ? 1f : 0f;
}

// Counts once per unit the attack flew to what it hits: per-unit damage (Long Barrel). A negative modifier falls off
// with distance.
[Serializable]
public class FiredDistanceCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => attack.DistanceTo(target);
}

// Measured against the weapon's range when it fired (Point Blank): counts fully within a share of the range, then less
// and less, down to atRangeEnd at the range's end, and stays there beyond it. A negative atRangeEnd turns the bonus
// into a penalty for long shots. Nothing for attacks without a weapon.
[Serializable]
public class RangeFalloffCondition : HitCondition
{
    [SerializeField, Range(0f, 1f)] private float fullWithin = 0.4f;
    [SerializeField] private float atRangeEnd = -0.5f;

    public override float Amount(Attack attack, IHittable target)
    {
        if (attack.FiredRange <= 0f)
            return 0f;

        float shareOfRange = attack.DistanceTo(target) / attack.FiredRange;
        return Mathf.Lerp(1f, atRangeEnd, Mathf.InverseLerp(fullWithin, 1f, shareOfRange));
    }
}

// Counts once per enemy the attack hit before this one, up to a limit: pierced, caught earlier in a blast, or earlier
// in a Tesla chain.
[Serializable]
public class EnemiesHitBeforeCondition : HitCondition
{
    [SerializeField, Min(0)] private int maxCounted = 5;

    public override float Amount(Attack attack, IHittable target) => Mathf.Min(attack.EnemiesHit, maxCounted);
}

// Counts for the share of hull the target is missing: fully at 0 hull, not at all at full hull (execute).
[Serializable]
public class TargetHullMissingCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => 1f - target.HullShare;
}

// Hits on a target with more than this share of its hull and active shields left, both together (Opening Shot).
[Serializable]
public class TargetAboveCondition : HitCondition
{
    [SerializeField, Range(0f, 1f)] private float share = 0.5f;

    public override float Amount(Attack attack, IHittable target) => target.HullAndShieldsShare > share ? 1f : 0f;
}

// Hits on a target with no other ship of its side within this distance: a lone enemy (Lightning Rod).
[Serializable]
public class TargetAloneCondition : HitCondition
{
    [SerializeField, Min(0f)] private float radius = 3f;

    public override float Amount(Attack attack, IHittable target)
    {
        int side = 1 << target.transform.gameObject.layer;
        foreach (Collider2D col in Physics2D.OverlapCircleAll(target.transform.position, radius, side))
        {
            var other = col.GetComponent<IHittable>();
            if (other != null && other != target && !other.IsDead)
                return 0f;
        }
        return 1f;
    }
}

// Hits on a target that has shields but none up: broken, or offline (Shield Breaker). Never one without shields. On-hit
// sets roll after the hit's damage, so the hit that breaks them counts.
[Serializable]
public class TargetShieldsDownCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) =>
        target.MaxShields > 0f && target.Shields <= 0f ? 1f : 0f;
}

// Hits on a target carrying any on-hit debuff (slow, stun, jam, exposed, disrupted; Effect.IsDebuff).
[Serializable]
public class TargetDebuffedCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => target.IsDebuffed ? 1f : 0f;
}

// Counts once per kind of debuff the target carries beyond the first, up to a limit. Kinds are told apart by their
// look (Full Exploit).
[Serializable]
public class DebuffKindsCondition : HitCondition
{
    [SerializeField, Min(0)] private int maxCounted = 2;

    public override float Amount(Attack attack, IHittable target) =>
        Mathf.Clamp(target.DebuffKinds - 1, 0, maxCounted);
}

// Counts for how slowly the attacking ship flew when the attack was fired: fully up to a third of its cruising speed,
// falling to 0 at full speed (Steady Aim).
[Serializable]
public class FiredSlowlyCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) =>
        1f - Mathf.InverseLerp(1f / 3f, 1f, attack.FiredSpeed);
}

// A percent of something, as true damage: the modifier's Flat is that percent (Flat 4 is 4% of the target's max
// hull). True damage comes after every multiplier and lands as it is, so no modifier changes it: not damage
// percents, damage taken, damage types, or resistances (user, 2026-12-16: "a percent part with enough multipliers
// would oneshot everything"; "lets keep those bonuses unaffected by modifiers. we can call that 'true damage'").
[Serializable]
public abstract class PercentOfCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => Whole(attack, target) / 100f;
    public override int Step => TrueDamageStep;

    // What the percent is of.
    protected abstract float Whole(Attack attack, IHittable target);
}

// Always holds, and its modifier is true damage: the modifier's Flat is added after every multiplier, so nothing
// changes it (reflected damage; user, 2026-12-16).
[Serializable]
public class TrueDamageCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => 1f;
    public override int Step => TrueDamageStep;
}

// A percent of the target's max hull.
[Serializable]
public class TargetMaxHullCondition : PercentOfCondition
{
    protected override float Whole(Attack attack, IHittable target) => target.MaxHull;
}

// A percent of the target's active shields.
[Serializable]
public class TargetShieldsCondition : PercentOfCondition
{
    protected override float Whole(Attack attack, IHittable target) => target.Shields;
}

// A percent of the max shields of the ship a blast went off at (Attack.Origin): Unstable Shields' burst, from the
// enemy whose shields broke. Nothing for attacks without one, so on a weapon's own shots it adds nothing.
[Serializable]
public class OriginMaxShieldsCondition : PercentOfCondition
{
    protected override float Whole(Attack attack, IHittable target) =>
        attack.Origin != null ? attack.Origin.MaxShields : 0f;
}

// A percent of the attacking ship's own max hull (Crushing Weight's rams). Nothing once the attacker is gone.
[Serializable]
public class AttackerMaxHullCondition : PercentOfCondition
{
    protected override float Whole(Attack attack, IHittable target) =>
        attack.Attacker != null ? attack.Attacker.MaxHull : 0f;
}

// Backstab, a critical hit: the hit comes from within the attack's backstab angle of straight above the target, its
// back (enemies face down). A hit from the target's own position (damage over time) never does.
[Serializable]
public class FromBehindCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target)
    {
        Vector2 offset = attack.From - (Vector2)target.transform.position;
        return offset.sqrMagnitude > 0.0001f && Vector2.Angle(Vector2.up, offset) < attack.Stats.BackstabAngle
            ? 1f : 0f;
    }
}
