using System;
using System.Collections.Generic;
using UnityEngine;

// Something else sets off the own triggers of the ship modules it targets: damage that would destroy the ship instead
// of a hull hit (Narrow Escape). What the triggers hand out and their cooldowns stay. For upgrades.
[Serializable]
public class ChangeTriggerEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("What sets them off now. Optional for the modes that wait for a hit, as on a trigger.")]
    [SerializeReference, SubclassSelector] private ShipCondition condition;
    [SerializeField] private TriggerMode mode;

    // The triggers it changed, to undo it when it ends.
    [NonSerialized] private List<TriggerEffect> changed;

    public override void ApplyToShip(Ship ship) => changed = new List<TriggerEffect>();

    public override void RemoveFromShip(Ship ship)
    {
        foreach (TriggerEffect trigger in changed)
            trigger.SetOffAsBefore();
    }

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        definition != null && definition.MatchesAnyTag(targetTags);

    // On every recalculation, so it also reaches the triggers of a module that evolved.
    public override void ApplyToModule(ModuleBase module)
    {
        foreach (TriggerEffect trigger in module.Ship.EffectManager.Running<TriggerEffect>())
            if (module.Owns(trigger) && !changed.Contains(trigger))
            {
                trigger.SetOffBy(condition, mode);
                changed.Add(trigger);
            }
    }
}
