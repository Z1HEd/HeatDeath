using System;
using System.Collections.Generic;
using UnityEngine;

// What an Explosion is released with: its prefab, size, damage, and knockback. The Explosion itself only runs the
// blast it's handed; these stats live on the module that owns them (an ability, a ship-module response), which adds
// them to its own stats so upgrades on its tag change them, and hands over the on-hit effects.
[Serializable]
public class ExplosionStats
{
    [SerializeField] private Explosion prefab;
    [Tooltip("The blast's diameter.")]
    [SerializeField] private ScalarStat diameter = new ScalarStat(StatType.BlastDiameter, 1f, 0.01f);
    [SerializeField] private ScalarStat damage = new ScalarStat(StatType.Damage, 0f, 0f);
    [Tooltip("Percent of each target's max hull added to the damage, so it keeps up with enemy scaling.")]
    [SerializeField] private ScalarStat percentMaxHullDamage = new ScalarStat(StatType.PercentMaxHullDamage, 0f, 0f);
    [SerializeField] private ScalarStat shieldDamageMultiplier = new ScalarStat(StatType.ShieldDamageMultiplier, 1f, -1f);
    [SerializeField] private ScalarStat hpDamageMultiplier = new ScalarStat(StatType.HPDamageMultiplier, 1f, -1f);
    [SerializeField] private ScalarStat backstabMultiplier = new ScalarStat(StatType.BackstabMultiplier, 1f, 0f);
    [SerializeField] private ScalarStat knockback = new ScalarStat(StatType.Knockback, 0f, 0f);
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's blasts.")]
    [SerializeField] private int detectLayer = 9;

    public void CollectStats(List<IStat> stats)
    {
        stats.Add(diameter);
        stats.Add(damage);
        stats.Add(percentMaxHullDamage);
        stats.Add(shieldDamageMultiplier);
        stats.Add(hpDamageMultiplier);
        stats.Add(backstabMultiplier);
        stats.Add(knockback);
    }

    // A copy with its numbers set by the module's modifiers, for a blast an effect releases (ExplodeEffect). The
    // effect's own stats belong to a shared definition, so they're never recalculated in place.
    public ExplosionStats ResolvedBy(ModuleBase module)
    {
        var copy = (ExplosionStats)MemberwiseClone();
        copy.diameter = diameter.Copy();
        copy.damage = damage.Copy();
        copy.percentMaxHullDamage = percentMaxHullDamage.Copy();
        copy.shieldDamageMultiplier = shieldDamageMultiplier.Copy();
        copy.hpDamageMultiplier = hpDamageMultiplier.Copy();
        copy.backstabMultiplier = backstabMultiplier.Copy();
        copy.knockback = knockback.Copy();

        var stats = new List<IStat>();
        copy.CollectStats(stats);
        foreach (var stat in stats)
            stat.Recalculate(module.Modifiers);
        return copy;
    }

    // Credited to the owner's module and ship. No weapon, so no focus fire or momentum.
    public Explosion Release(ModuleBase owner, Vector2 at, HitEffects effects)
    {
        var payload = new HitPayload(damage, shieldDamageMultiplier, hpDamageMultiplier, backstabMultiplier, knockback,
            new DamageBonuses { PercentMaxHull = percentMaxHullDamage }, owner.ModuleDefinition, owner.Ship, null);
        Explosion instance = UnityEngine.Object.Instantiate(prefab, at, owner.transform.rotation);
        instance.Initialize(payload, at, effects, diameter, detectLayer);
        return instance;
    }
}
