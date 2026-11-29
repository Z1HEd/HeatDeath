using System;
using System.Collections.Generic;
using UnityEngine;

// What a Reaction does when it reacts, picked per module with SubclassSelector.
[Serializable]
public abstract class ReactionResponse
{
    public abstract void Run(ShipModule module);
    // Every tick, whether or not the reaction runs, for responses with phases of their own.
    public virtual void Tick(ShipModule module) {}
    public virtual void OnDestroy(ShipModule module) {}

    // Stats that upgrades on the module's tag can change, such as an explosion's damage. Called before Run.
    public virtual void CollectStats(List<IStat> stats) {}
}

// Restores shares of max hull and shields at once (Recycler: each kill repairs a little).
[Serializable]
public class Repair : ReactionResponse
{
    [Tooltip("Percent of max hull restored.")]
    [SerializeField] private ScalarStat hull = new ScalarStat(StatType.RepairHull, 0f, 0f);
    [Tooltip("Percent of max shields restored.")]
    [SerializeField] private ScalarStat shields = new ScalarStat(StatType.RepairShields, 0f, 0f);

    public override void Run(ShipModule module) => module.Ship.CoreModule.Repair(hull, shields);

    public override void CollectStats(List<IStat> stats)
    {
        stats.Add(hull);
        stats.Add(shields);
    }
}

// An explosion around the ship, hitting the enemies it reaches (Shield Burst, Shockwave).
[Serializable]
public class Explode : ReactionResponse
{
    [SerializeField] private ExplosionStats explosion = new ExplosionStats();
    [Tooltip("Applied to the ships the explosion hits.")]
    [SerializeReference, SubclassSelector] private List<Effect> hitEffects = new();

    public override void Run(ShipModule module) =>
        explosion.Release(module, module.Ship.transform.position, module.EmitHits(hitEffects));

    public override void CollectStats(List<IStat> stats) => explosion.CollectStats(stats);
}

// A timed buff, and optionally a second phase once it ends (an enemy's Overdrive, then its burnout). Running it again
// while it lasts restarts it instead of stacking: see EffectManager.SetEffects.
[Serializable]
public class ApplyEffects : ReactionResponse
{
    [Tooltip("Give each effect a duration: the buff lasts as long as they do. Duration upgrades on the module scale them.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    [Tooltip("Applied when the buff ends, for their own durations, with what upgrades add to the after part " +
             "(BuffEffectsEffect, BuffPart.After: Phase Strike after Phase Shroud).")]
    [SerializeReference, SubclassSelector] private List<Effect> afterEffects = new();

    // When the buff ends and the after phase starts; infinite while none is due.
    [NonSerialized] private float afterAt = float.PositiveInfinity;
    // The after phase's own effect source, so the two phases don't replace each other's effects.
    [NonSerialized] private object afterPhase;

    public override void Run(ShipModule module)
    {
        WarnIfEndless(module, effects);
        WarnIfEndless(module, afterEffects);

        List<Effect> buff = module.EmitBuff(effects);
        module.Ship.EffectManager.SetEffects(this, buff);

        // Always due, even with no after effects of its own: upgrades may add to it.
        float longest = 0f;
        foreach (var effect in buff)
            longest = Mathf.Max(longest, effect.Duration);
        afterAt = Time.time + longest;
    }

    public override void Tick(ShipModule module)
    {
        if (Time.time < afterAt)
            return;
        afterAt = float.PositiveInfinity;
        afterPhase ??= new object();
        module.Ship.EffectManager.SetEffects(afterPhase, module.EmitBuff(afterEffects, BuffPart.After));
    }

    public override void OnDestroy(ShipModule module)
    {
        module.Ship.EffectManager.ClearEffects(this);
        if (afterPhase != null)
            module.Ship.EffectManager.ClearEffects(afterPhase);
    }

    private static void WarnIfEndless(ShipModule module, List<Effect> list)
    {
        foreach (var effect in list)
            if (effect != null && float.IsPositiveInfinity(effect.Duration))
                Debug.LogWarning($"{module.ModuleDefinition.DisplayName}: a triggered effect has no duration, so it never ends", module);
    }
}
