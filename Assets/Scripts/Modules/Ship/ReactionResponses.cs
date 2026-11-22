using System;
using System.Collections.Generic;
using UnityEngine;

// What a Reaction does when it reacts, picked per module with SubclassSelector.
[Serializable]
public abstract class ReactionResponse
{
    public abstract void Run(ShipModule module);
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

// A timed buff. Running it again while it lasts restarts it instead of stacking: see EffectManager.SetEffects.
[Serializable]
public class ApplyEffects : ReactionResponse
{
    [Tooltip("Give each effect a duration: the buff lasts as long as they do. Duration upgrades on the module scale them.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();

    public override void Run(ShipModule module)
    {
        foreach (var effect in effects)
            if (effect != null && float.IsPositiveInfinity(effect.Duration))
                Debug.LogWarning($"{module.ModuleDefinition.DisplayName}: a triggered effect has no duration, so it never ends", module);

        module.Ship.EffectManager.SetEffects(this, module.EmitBuff(effects));
    }

    public override void OnDestroy(ShipModule module) => module.Ship.EffectManager.ClearEffects(this);
}
