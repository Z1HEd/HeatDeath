using System;
using System.Collections.Generic;
using UnityEngine;

// Every condition checked against an attack and its target as it lands (see HitCondition). Distances are how far the
// attack flew to what it hits (Attack.DistanceTo): from where it was fired, each ricochet adding its stretch, except
// AttackerWithinCondition's. Damage over time and hazard zones come from nowhere, so no other distance or position
// condition counts for them (PositionCondition). A percent of something is a modifier whose Flat is that percent (Flat 4 with TargetMaxHull is
// 4% of the target's max hull); most are marked true damage (StatModifierEffect's switch), so modifiers can't
// multiply them into one-shots (user, 2026-12-16: "a percent part with enough multipliers would oneshot everything").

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

// Damage that lingers instead of a hit: damage over time and hazard zones, from any module (Corrosive Nanites).
[Serializable]
public class LingeringDamageCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => attack.Lingering ? 1f : 0f;
}

// Hits fired (or rams made) from within this distance of what they hit. On a resistance, that's damage from enemies
// close by when they fired.
[Serializable]
public class FiredWithinCondition : PositionCondition
{
    [SerializeField] private float range = 3f;

    protected override float AmountFrom(Attack attack, IHittable target) =>
        attack.DistanceTo(target) <= range ? 1f : 0f;
}

// Hits fired from at least this distance of what they hit: on an on-hit set, long shots (Far Shot).
[Serializable]
public class FiredBeyondCondition : PositionCondition
{
    [SerializeField] private float range = 6f;

    protected override float AmountFrom(Attack attack, IHittable target) =>
        attack.DistanceTo(target) >= range ? 1f : 0f;
}

// The attacking ship is within this distance of what it hits as the hit lands, wherever it was when it fired, damage
// over time included (user, 2026-12-30). On scrap gain, kills close to the player (Close Haul).
[Serializable]
public class AttackerWithinCondition : HitCondition
{
    [SerializeField, Min(0f)] private float range = 4f;

    public override float Amount(Attack attack, IHittable target) => attack.Attacker != null
        && Vector2.Distance(attack.Attacker.transform.position, target.transform.position) <= range ? 1f : 0f;
}

// Counts once per unit the attack flew to what it hits: per-unit damage (Long Barrel). A negative modifier falls off
// with distance.
[Serializable]
public class FiredDistanceCondition : PositionCondition
{
    protected override float AmountFrom(Attack attack, IHittable target) => attack.DistanceTo(target);
}

// Measured against the weapon's range when it fired (Point Blank): counts fully within a share of the range, then less
// and less, down to atRangeEnd at the range's end, and stays there beyond it. A negative atRangeEnd turns the bonus
// into a penalty for long shots. Nothing for attacks without a weapon.
[Serializable]
public class RangeFalloffCondition : PositionCondition
{
    [SerializeField, Range(0f, 1f)] private float fullWithin = 0.4f;
    [SerializeField] private float atRangeEnd = -0.5f;

    protected override float AmountFrom(Attack attack, IHittable target)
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

// The hit destroyed its target: on an on-hit set, for a blast, since other effects don't land on a destroyed ship
// (Overkill). Never on damage, which is worked out before the hit lands.
[Serializable]
public class TargetDestroyedCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => target.HullShare <= 0f ? 1f : 0f;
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

// Counts for the share of its max shields the target has up: in full at full shields, nothing once they're down or
// offline, or on a target without any (Melting Beam).
[Serializable]
public class TargetShieldsLeftCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) =>
        target.MaxShields > 0f ? Mathf.Clamp01(target.Shields / target.MaxShields) : 0f;
}

// Hits on a target carrying any debuff (slow, stun, jam, exposed, burning; EffectKind.IsDebuff).
[Serializable]
public class TargetDebuffedCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => target.DebuffKinds > 0 ? 1f : 0f;
}

// Counts once per kind of debuff the target carries, up to a limit: every kind (Cruel Light), or only those beyond the
// first (Full Exploit).
[Serializable]
public class DebuffKindsCondition : HitCondition
{
    [SerializeField, Min(0)] private int maxCounted = 2;
    [SerializeField] private bool countFirst;

    public override float Amount(Attack attack, IHittable target) =>
        Mathf.Clamp(target.DebuffKinds - (countFirst ? 0 : 1), 0, maxCounted);
}

// Counts for how slowly the attacking ship flew when the attack was fired: fully up to a third of its cruising speed,
// falling to 0 at full speed (Steady Aim).
[Serializable]
public class FiredSlowlyCondition : ShotCondition
{
    public override float Amount(Attack attack) => 1f - Mathf.InverseLerp(1f / 3f, 1f, attack.FiredSpeed);
}

// Counts for how fast the attacking ship flew when the attack was fired: nothing standing still, fully at its cruising
// speed and above (Strafing Fire).
[Serializable]
public class FiredFastCondition : ShotCondition
{
    public override float Amount(Attack attack) => Mathf.Clamp01(attack.FiredSpeed);
}

// Counts once per enemy near the attacking ship when the attack is fired, up to a limit (Brawler).
[Serializable]
public class EnemiesNearAttackerCondition : ShotCondition
{
    [SerializeField] private LayerMask enemies;
    [SerializeField, Min(0f)] private float radius = 5f;
    [SerializeField, Min(0)] private int maxCounted = 4;

    public override float Amount(Attack attack) => attack.Attacker == null ? 0f : Mathf.Min(maxCounted,
        RangeDetector.HittablesAround(attack.Attacker.transform.position, radius, enemies).Count);
}

// Counts once per enemy near the ship that's hit, up to a limit: on damage taken, protection in a crowd (Swarm Guard).
[Serializable]
public class EnemiesNearTargetCondition : HitCondition
{
    [SerializeField] private LayerMask enemies;
    [SerializeField, Min(0f)] private float radius = 5f;
    [SerializeField, Min(0)] private int maxCounted = 4;

    public override float Amount(Attack attack, IHittable target) => Mathf.Min(maxCounted,
        RangeDetector.HittablesAround(target.transform.position, radius, enemies).Count);
}

// Counts for the part of a hit that's above a share of the target's max hull, or of its max shields: nothing for a hit
// up to that share, a half for one twice as big. On Hull Damage Taken, -25% takes a quarter off that part and leaves the
// rest (Layered Armor); on Shield Damage Taken, with Of Shields on, the same for shields (Layered Shields). The hit
// counts as it was dealt to that part, before the target's reductions; its true damage doesn't.
[Serializable]
public class OversizedHitCondition : HitCondition
{
    [SerializeField, Range(0f, 1f)] private float share = 0.25f;
    [Tooltip("The share is of max shields, and the hit counts as dealt to shields. Off: of max hull, and to the hull.")]
    [SerializeField] private bool ofShields;

    public override float Amount(Attack attack, IHittable target)
    {
        ScalarStat damageType = ofShields ? attack.Stats.ShieldDamage : attack.Stats.HullDamage;
        float dealt = attack.Stats.Damage.For(attack, target, out _) * damageType.For(attack, target)
                      * attack.DamageScale;
        float limit = (ofShields ? target.MaxShields : target.MaxHull) * share;
        return dealt > limit ? 1f - limit / dealt : 0f;
    }
}

// A percent of the target's max hull.
[Serializable]
public class TargetMaxHullCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => target.MaxHull / 100f;
}

// A percent of the target's active shields.
[Serializable]
public class TargetShieldsCondition : HitCondition
{
    public override float Amount(Attack attack, IHittable target) => target.Shields / 100f;
}

// A percent of the max shields of the ship a blast went off at (Attack.Origin): Unstable Shields' burst, from the
// enemy whose shields broke. Nothing for attacks without one, so on a weapon's own shots it adds nothing.
[Serializable]
public class OriginMaxShieldsCondition : ShotCondition
{
    public override float Amount(Attack attack) => attack.Origin != null ? attack.Origin.MaxShields / 100f : 0f;
}

// The same for its max hull (Overkill: a destroyed enemy's blast).
[Serializable]
public class OriginMaxHullCondition : ShotCondition
{
    public override float Amount(Attack attack) => attack.Origin != null ? attack.Origin.MaxHull / 100f : 0f;
}

// A percent of the attacking ship's own max hull (Crushing Weight's rams). Nothing once the attacker is gone.
[Serializable]
public class AttackerMaxHullCondition : ShotCondition
{
    public override float Amount(Attack attack) => attack.Attacker != null ? attack.Attacker.MaxHull / 100f : 0f;
}

// Counts for the share of hull the attacking ship is missing: fully close to 0 hull, not at all at full hull (Jagged
// Edges). Nothing once the attacker is gone.
[Serializable]
public class AttackerHullMissingCondition : ShotCondition
{
    public override float Amount(Attack attack) => attack.Attacker != null ? 1f - attack.Attacker.HullShare : 0f;
}

// A percent of the active shields the attacking ship has as it fires (Shield Fuel). Nothing once the attacker is gone.
[Serializable]
public class AttackerShieldsCondition : ShotCondition
{
    public override float Amount(Attack attack) => attack.Attacker != null ? attack.Attacker.Shields / 100f : 0f;
}

// A percent of the attacking ship's ramming damage, without the ram's speed (Spiked Chain). Nothing once the attacker
// is gone.
[Serializable]
public class AttackerRammingCondition : ShotCondition
{
    public override float Amount(Attack attack) =>
        attack.Attacker != null ? attack.Attacker.CoreModule.RammingDamage / 100f : 0f;
}

// A percent of the damage the attacking ship blocked since it last became invincible (Payback). Nothing once the
// attacker is gone.
[Serializable]
public class AttackerBlockedDamageCondition : ShotCondition
{
    public override float Amount(Attack attack) =>
        attack.Attacker != null ? attack.Attacker.CoreModule.DamageBlocked / 100f : 0f;
}

// Backstab, a critical hit: the hit comes from within the attack's backstab angle of straight above the target, its
// back (enemies face down). A hit from the target's own position never does.
[Serializable]
public class FromBehindCondition : PositionCondition
{
    protected override float AmountFrom(Attack attack, IHittable target)
    {
        Vector2 offset = attack.From - (Vector2)target.transform.position;
        return offset.sqrMagnitude > 0.0001f && Vector2.Angle(Vector2.up, offset) < attack.Stats.BackstabAngle
            ? 1f : 0f;
    }
}
