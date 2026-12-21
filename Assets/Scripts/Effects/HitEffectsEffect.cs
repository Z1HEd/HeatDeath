using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Gives the modules it targets extra on-hit effects: shots that slow, stun, jam, or expose. For upgrades.
[Serializable]
public class HitEffectsEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("Chance per hit that the effects apply: each ship a shot hits, and each blast, rolls on its own. Stacks " +
             "multiply it, up to 1, while this effect's Stacking scales its strength.")]
    [SerializeField, Range(0f, 1f)] private float chance = 1f;
    [Tooltip("Optional: only hits that meet it roll, checked against the ship that's hit (fired from beyond a " +
             "distance: long shots).")]
    [SerializeReference, SubclassSelector] private HitCondition condition;
    [Tooltip("Applied to the ship that's hit. Each one's Stacking decides what stacks raise: usually Neither, so a " +
             "debuff keeps the strength and duration it's sized for and stacks only raise the chance.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new List<Effect>();
    [Tooltip("Seconds after its effects end that a ship they landed on ignores this set, repeats included, so a fast " +
             "weapon can't keep it on (Suppressive Fire on the Minigun). 0: never.")]
    [SerializeField, Min(0f)] private float immunity;

    public float Chance => chance;
    public HitCondition Condition => condition;
    public float Immunity => immunity;
    public IReadOnlyList<Effect> Effects => effects;

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        definition != null && definition.MatchesAnyTag(targetTags);

    public override void ApplyToModule(ModuleBase module) => module.GrantHitEffects(this);

    // Chance first, then each effect's duration and strength, so EffectManager.SetEffects replaces the copy when
    // stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other)
    {
        if (other is not HitEffectsEffect o || o.effects.Count != effects.Count)
            return true;
        if (chance != o.chance)
            return chance > o.chance;

        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] == null || o.effects[i] == null)
                continue;
            if (effects[i].Duration != o.effects[i].Duration)
                return effects[i].Duration > o.effects[i].Duration;
            if (!effects[i].IsAtLeastAsStrongAs(o.effects[i]))
                return false;
        }
        return true;
    }

    protected override Effect Stacked(float times)
    {
        var copy = (HitEffectsEffect)base.Stacked(times);
        copy.chance = Mathf.Min(1f, chance * StrengthTimes(times));
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
