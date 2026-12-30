using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Each time its ship's purple shields block a debuff, hands its effects to the ship that sent it (Backfire's jam). They
// land as on-hit effects do, so that ship's own purple shields block them too.
[Serializable]
public class BlockedDebuffEffect : Effect
{
    [Tooltip("Handed to the attacker like on-hit effects, so give them durations.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();

    [NonSerialized] private ModuleBase module;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship) => ship.OnDebuffBlocked += HandBack;

    public override void RemoveFromShip(Ship ship) => ship.OnDebuffBlocked -= HandBack;

    private void HandBack(Ship attacker)
    {
        if (module == null || attacker == null || attacker.IsDead || attacker.BlocksControl)
            return;
        foreach (Effect effect in module.EmitEffects(effects))
            attacker.EffectManager.AddHitEffect(effect);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not BlockedDebuffEffect o || AreAtLeastAsStrong(effects, o.effects);

    // Stacks reach what it hands out, each by its own Stacking.
    protected override Effect Stacked(float times)
    {
        var copy = (BlockedDebuffEffect)base.Stacked(times);
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
