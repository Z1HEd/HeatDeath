using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Hands its effects to the ship this one rammed last, as on-hit effects: what a trigger on rams (RammedCondition)
// does to the enemy, once per the trigger's cooldown (Chain Grappler's chain). With them come the on-hit effects the
// module is granted (HitEffectsEffect), as with a hit: Chain Grappler's lock is one, so its blasts (Chain Field) hand out the same
// lock, and an enemy that both catch gets it once. Instant. While there's nothing to act on (the ram killed it, or its
// purple shields block control, as they block every on-hit effect), the trigger doesn't fire, so it keeps its
// cooldown for the next ram.
[Serializable]
public class RammedShipEffect : Effect
{
    [Tooltip("Handed to the rammed ship like on-hit effects, so give them durations.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    [Tooltip("Optional. Flung from this ship to the rammed one as it hands them out (Chain Grappler's chain).")]
    [SerializeField] private LinkLine look;

    // Copied through the module, so they keep its numbers: durations under its Duration modifier, damage credited to it.
    [NonSerialized] private HitEffects handedOut;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase module) => handedOut = module.EmitHitEffects(effects);

    public override bool HasTarget(Ship ship) => CanReach(ship.LastRammed);

    public override void ApplyToShip(Ship ship)
    {
        Ship target = ship.LastRammed;
        if (!CanReach(target))
            return;
        foreach (var effect in handedOut?.Roll() ?? effects)
            if (effect != null)
                target.EffectManager.AddHitEffect(effect.Copy());
        if (look != null)
            UnityEngine.Object.Instantiate(look).Launch(ship.transform, target.transform);
    }

    private static bool CanReach(Ship target) => target != null && !target.IsDead && !target.BlocksControl;

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not RammedShipEffect o || AreAtLeastAsStrong(effects, o.effects);

    // Stacks and multipliers reach what it hands out, each by its own Stacking.
    protected override Effect Stacked(float times)
    {
        var copy = (RammedShipEffect)base.Stacked(times);
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
