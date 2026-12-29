using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Puts an effect of a kind on a ship: a stun for 0.5 s, a slow of 50% for 2 s. The kind says what it does (EffectKind),
// this says how strong it is and how long it lasts. What happens when a ship already has one of the kind is up to
// EffectManager.AddHitEffect.
[Serializable]
public class StatusEffect : Effect
{
    [SerializeField] private EffectKind kind;
    [Tooltip("How many times over the kind's effects count: 50 for a slow of 50%, 5 for a fire dealing 5 damage per " +
             "second, 1 for a stun.")]
    [SerializeField] private float strength = 1f;

    // This copy's own effects of the kind, at its strength. They go by its time and stacks.
    [NonSerialized] private List<Effect> parts;

    public override EffectKind Kind => kind;

    public override bool IsAtLeastAsStrongAs(Effect other) => other is not StatusEffect o || strength >= o.strength;

    // The first copy takes its parts from the kind, and copies of it keep what a module gave them (OnEmittedBy).
    protected override Effect Stacked(float times)
    {
        var copy = (StatusEffect)base.Stacked(times);
        copy.strength = strength * StrengthTimes(times);
        copy.parts = parts == null
            ? kind.Effects.Select(effect => effect.Copy(copy.strength)).ToList()
            : parts.Select(part => part.Copy(StrengthTimes(times))).ToList();
        foreach (Effect part in copy.parts)
            part.MakePartOf(copy);
        return copy;
    }

    public override bool Update(float delta)
    {
        foreach (Effect part in parts)
            part.Update(delta);
        return base.Update(delta);
    }

    public override void OnEmittedBy(ModuleBase module)
    {
        foreach (Effect part in parts)
            part.OnEmittedBy(module);
    }

    public override void ApplyToShip(Ship ship)
    {
        foreach (Effect part in parts)
            part.ApplyToShip(ship);
    }

    public override void RemoveFromShip(Ship ship)
    {
        foreach (Effect part in parts)
            part.RemoveFromShip(ship);
    }

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        parts.Exists(part => part.IsApplicableTo(definition));

    public override void ApplyToModule(ModuleBase module)
    {
        foreach (Effect part in parts)
            if (part.IsApplicableTo(module.ModuleDefinition))
                part.ApplyToModule(module);
    }

    public override void ApplyToAppearance(ShipAppearance appearance)
    {
        foreach (Effect part in parts)
            part.ApplyToAppearance(appearance);
    }

    // Every part is asked, so each one notes its condition's new state.
    public override bool ConditionChanged(Ship ship)
    {
        bool changed = false;
        foreach (Effect part in parts)
            changed |= part.ConditionChanged(ship);
        return changed;
    }
}
