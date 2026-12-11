using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Adds effects to the buffs of the modules it targets: an ability's, or what a trigger the module hands out gives. For
// upgrades: they strengthen a buff without scaling what's already in it, so its drawbacks stay as they are. Stacks
// multiply the added effects' strength, and the module hands them out at its own multiplier, like its own effects.
[Serializable]
public class BuffEffectsEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("Added to the buff, which ends as a whole: an ability's when the ability does, a trigger's with its " +
             "longest timed effect. Effects without a duration last the whole buff. For something after it, add a " +
             "DelayedEffect without a duration (Phase Strike).")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new List<Effect>();

    public IReadOnlyList<Effect> Effects => effects;

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        definition != null && definition.MatchesAnyTag(targetTags);

    public override void ApplyToModule(ModuleBase module) => module.GrantBuffEffects(this);

    // By each added effect's strength, so EffectManager.SetEffects replaces the copy when stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other)
    {
        if (other is not BuffEffectsEffect o || o.effects.Count != effects.Count)
            return true;

        for (int i = 0; i < effects.Count; i++)
            if (effects[i] != null && o.effects[i] != null && !effects[i].IsAtLeastAsStrongAs(o.effects[i]))
                return false;
        return true;
    }

    protected override Effect Stacked(float times)
    {
        var copy = (BuffEffectsEffect)base.Stacked(times);
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
