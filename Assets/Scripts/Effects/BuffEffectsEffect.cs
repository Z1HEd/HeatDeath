using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Which buff of a module added effects join.
public enum BuffPart
{
    During = 0, // An ability while it's active, or a ship module's triggered buff.
    After = 1   // What a timed ability (Reaper's, after Ghost) or a ship module's buff (Phase Shroud's) gives when it ends.
}

// Adds effects to the buffs of the modules it targets, an ability's or a triggered ship module's. For upgrades: they
// strengthen a buff without scaling what's already in it, so its drawbacks stay as they are. Stacks multiply the added
// effects' strength, and the module hands them out at its own multiplier, like its own effects.
[Serializable]
public class BuffEffectsEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [SerializeField] private BuffPart part;
    [Tooltip("Added to the buff. A ship module's buff and an after-buff last as long as their effects, so give these " +
             "durations like the buff's own. An ability's own buff ends with the ability, so these can be infinite.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new List<Effect>();

    public BuffPart Part => part;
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
