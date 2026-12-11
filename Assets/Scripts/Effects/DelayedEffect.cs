using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Holds effects and hands them out when it ends: when its duration (the delay) runs out, or when the buff it's part
// of ends first (EffectManager.EndEffects: an ability ending, a trigger's buff running its length). Without a duration
// it waits for the buff's end, which makes it an after phase: Reaper's buff after Ghost, the Harbringer's burnout after
// Overdrive. As an on-hit effect it needs a duration, and its effects land on the ship it hit like any on-hit effect
// (slots, repeats). Nested ones need durations, since what it hands out isn't part of a buff that ends.
// Handed out again, its effects replace the ones it handed out before instead of stacking.
[Serializable]
public class DelayedEffect : Effect
{
    [Tooltip("Handed out when it ends. Give the lasting ones durations.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();

    [NonSerialized] private Ship ship;
    [NonSerialized] private bool asHitEffect;
    [NonSerialized] private bool released;

    // Copied through the module while it's there, so they keep its numbers (durations under its Duration modifier,
    // damage credited to it) even if it's gone when the delay ends.
    public override void OnEmittedBy(ModuleBase module) => effects = module.EmitEffects(effects);

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        asHitEffect = target.EffectManager.IsHitEffect(this);
        if (asHitEffect && float.IsPositiveInfinity(Duration))
            Debug.LogWarning($"{target.name}: a delayed on-hit effect has no duration, so it never hands its effects out", target);
    }

    public override bool Update(float delta)
    {
        bool running = base.Update(delta);
        if (!running)
            Release();
        return running;
    }

    public override void OnBuffEnded(Ship target) => Release();

    private void Release()
    {
        if (released)
            return;
        released = true;

        foreach (var effect in effects)
            if (!effect.IsInstant && float.IsPositiveInfinity(effect.Duration))
                Debug.LogWarning($"{ship.name}: a delayed effect hands out an effect with no duration, so it never ends", ship);

        if (asHitEffect)
            foreach (var effect in effects)
                ship.EffectManager.AddHitEffect(effect);
        else
            ship.EffectManager.SetEffects(Template, effects);
    }

    // Each waits for its own end: none waits behind another in a slot.
    public override bool SharesSlotWith(Effect other) => false;

    // On hit, the first hit starts the delay and repeats are ignored until it ends, so steady fire can't keep pushing
    // it back (user).
    public override void OnRepeated(Effect repeat) {}

    // Nothing has landed yet: only what it hands out makes the target debuffed (user).
    public override bool IsDebuff => false;

    // By each held effect's duration, then strength, so EffectManager.SetEffects replaces the copy when stacks change
    // either (Jamming Chains' stacks lengthen the jam it holds).
    public override bool IsAtLeastAsStrongAs(Effect other)
    {
        if (other is not DelayedEffect o || o.effects.Count != effects.Count)
            return true;

        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].Duration != o.effects[i].Duration)
                return effects[i].Duration > o.effects[i].Duration;
            if (!effects[i].IsAtLeastAsStrongAs(o.effects[i]))
                return false;
        }
        return true;
    }

    // Stacks and multipliers reach what it holds, each by its own Stacking.
    protected override Effect Stacked(float times)
    {
        var copy = (DelayedEffect)base.Stacked(times);
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
