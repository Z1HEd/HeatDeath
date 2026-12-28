using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StatModifierEffect : Effect
{
    [SerializeField] private StatType stat;
    [SerializeField] private StatModifier statModifier;
    [Tooltip("Added once per player level on top of statModifier, up to GameController's level scaling cap: weak " +
             "early, strong late.")]
    [SerializeField] private StatModifier perLevel;
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("Applies only while this holds. None: always. A ship condition (shields up, hull below a share, ...) " +
             "works on any stat. A hit condition counts for each hit as much as it says (fully, not at all, or an " +
             "amount: per unit of distance, per enemy hit before), and works only on a stat read per hit: damage, " +
             "damage types, knockback, damage taken, resistances, lifesteal.")]
    [SerializeReference, SubclassSelector] private Condition condition;
    [Tooltip("True damage, for a Damage Flat: added after every multiplier, so nothing changes it, not damage " +
             "bonuses, the target's damage taken, damage types, or resistances; only the hit's share. A fixed amount " +
             "without a condition, or a percent of something with one (TargetMaxHull: Flat 4 is 4% of max hull).")]
    [SerializeField] private bool trueDamage;
    // Whether the ship condition held when this copy was last applied or checked.
    [NonSerialized] private bool conditionHeld;

    // The modifier at the player's current level, up to the cap, once per stack (a mark hit again). The player's
    // effects are recalculated on each level-up.
    public StatModifier CurrentModifier
    {
        get
        {
            int level = GameController.Instance != null ? GameController.Instance.ScalingLevel : 0;
            return new StatModifier(statModifier.Flat + perLevel.Flat * level,
                                    statModifier.Percent + perLevel.Percent * level) * Stacks;
        }
    }
    public StatModifierEffect(){}
    public StatModifierEffect(StatType stat, StatModifier statModifier, List<TagDefinition> targetTags, ResourceStat duration)
    {
        this.stat = stat;
        this.statModifier = statModifier;
        this.targetTags = targetTags;
        this.duration = duration;
    }

    public override bool IsApplicableTo(ModuleDefinition moduleDefinition)
    {
        if (moduleDefinition == null) return false;
        return moduleDefinition.MatchesAnyTag(targetTags);
    }

    public override void ApplyToModule(ModuleBase module)
    {
        if (condition is ShipCondition shipCondition)
        {
            conditionHeld = shipCondition.Holds(module.Ship);
            if (!conditionHeld)
                return;
        }
        if (IsPerHit)
            module.AddHitModifier(stat, condition as HitCondition, CurrentModifier, trueDamage);
        else
            module.AddModifier(stat, CurrentModifier);
    }

    // Adds its modifier to stats outside a module: damage over time's own bonuses (DamageOverTimeEffect). Nothing
    // watches ship conditions there, so with one it adds nothing.
    public void AddTo(StatModifiers modifiers)
    {
        if (condition is ShipCondition)
            return;
        if (IsPerHit)
            modifiers.AddForHits(stat, condition as HitCondition, CurrentModifier, trueDamage);
        else
            modifiers.Add(stat, CurrentModifier);
    }

    // Counted for each hit: with a hit condition, or as true damage, which comes after the plain modifiers.
    private bool IsPerHit => condition is HitCondition || trueDamage;

    public override bool ConditionChanged(Ship ship)
    {
        if (condition is not ShipCondition shipCondition || shipCondition.Holds(ship) == conditionHeld)
            return false;

        conditionHeld = !conditionHeld;
        return true;
    }

    // Same stat, targets, and condition, same direction: a slow and a speed-up never share a slot. Conditions match
    // by asset, so only copies of the same effect share one when it has a condition.
    public override bool SharesSlotWith(Effect other)
    {
        return other is StatModifierEffect o
            && o.stat == stat
            && Mathf.Sign(Direction) == Mathf.Sign(o.Direction)
            && HasSameTags(o.targetTags)
            && ReferenceEquals(condition, o.condition);
    }

    // Percent decides first, flat breaks ties, then the same for the per-level part.
    public override bool IsAtLeastAsStrongAs(Effect other)
    {
        if (other is not StatModifierEffect o)
            return true;

        int order = CompareSize(statModifier.Percent, o.statModifier.Percent);
        if (order == 0) order = CompareSize(statModifier.Flat, o.statModifier.Flat);
        if (order == 0) order = CompareSize(perLevel.Percent, o.perLevel.Percent);
        if (order == 0) order = CompareSize(perLevel.Flat, o.perLevel.Flat);
        return order >= 0;
    }

    private static int CompareSize(float a, float b) => Mathf.Abs(a).CompareTo(Mathf.Abs(b));

    private float Direction
    {
        get
        {
            StatModifier current = CurrentModifier;
            return current.Percent != 0f ? current.Percent : current.Flat;
        }
    }

    private bool HasSameTags(List<TagDefinition> otherTags)
    {
        if (targetTags.Count != otherTags.Count)
            return false;

        foreach (var tag in targetTags)
            if (!otherTags.Contains(tag))
                return false;

        return true;
    }

    protected override Effect Stacked(float times)
    {
        var copy = (StatModifierEffect)base.Stacked(times);
        float strength = StrengthTimes(times);
        copy.statModifier = statModifier * strength;
        copy.perLevel = perLevel * strength;
        return copy;
    }
}
