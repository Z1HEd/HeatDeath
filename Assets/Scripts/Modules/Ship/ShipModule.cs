using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// A drafted module with one role, such as defense, mobility, or economy. It isn't a weapon, though it may deal
// incidental damage (reflection, a blast on a trigger). It gives the ship its effects for as long as it's installed;
// what it does on a condition is a TriggerEffect among them. Its effects have the strength they're set to: upgrades on
// its tag change their numbers (duration, cooldown) or add effects to its buff, never scale it as a whole.
public class ShipModule : ModuleBase
{
    [Tooltip("What the module does: effects the ship has while it's installed, triggers included.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    private bool installed;
    // The copies the ship has, whose triggers run the module's buff.
    private List<Effect> handedOut = new();

    protected override void Start()
    {
        base.Start();
        Install();
    }

    // Hands the ship its effects. ModuleManager calls it as the module is added, so a ship rebuilt mid-frame (core
    // evolution) has them before its hull and shields are set; a module placed on a prefab gets them in Start.
    public void Install()
    {
        if (installed)
            return;
        installed = true;
        handedOut = EmitEffects(effects);
        Ship.EffectManager.SetEffects(this, handedOut);
    }

    public override bool Owns(Effect effect) => effects.Contains(effect.Template);

    // Fires its triggers that are ready, whether or not their conditions hold (Provoked: a hit starts the rage).
    public override void StartBuff()
    {
        foreach (TriggerEffect trigger in handedOut.OfType<TriggerEffect>())
            trigger.TryFire();
    }

    public override void ExtendBuff(float seconds)
    {
        foreach (TriggerEffect trigger in handedOut.OfType<TriggerEffect>())
            trigger.ExtendBuff(seconds);
    }

    protected override void OnDestroy()
    {
        Ship.EffectManager.ClearEffects(this);
        base.OnDestroy();
    }
}
