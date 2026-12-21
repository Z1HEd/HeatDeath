using System;
using System.Collections.Generic;
using UnityEngine;

// What an Explosion is released with: its prefab, size, and what it hits with. The Explosion itself only runs the
// blast it's handed; these stats live on the module that owns them (an ability, a ship-module response), which adds
// them to its own stats so upgrades on its tag change them, and hands over the on-hit effects.
[Serializable]
public class ExplosionStats
{
    [SerializeField] private Explosion prefab;
    [Tooltip("The blast's diameter.")]
    [SerializeField] private ScalarStat diameter = new ScalarStat(StatType.BlastDiameter, 1f, 0.01f);
    [Tooltip("True damage, a percent of each target's max hull, is a modifier on the module with a hit condition (a " +
             "built-in effect: Damage Flat 2 with TargetMaxHull is 2% of max hull).")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's blasts.")]
    [SerializeField] private int detectLayer = 9;

    public void CollectStats(List<IStat> stats)
    {
        stats.Add(diameter);
        hitterStats.CollectStats(stats);
    }

    // A copy with its numbers set by the module's modifiers, for a blast an effect releases (ExplodeEffect). The
    // effect's own stats belong to a shared definition, so they're never recalculated in place.
    public ExplosionStats ResolvedBy(ModuleBase module)
    {
        var copy = (ExplosionStats)MemberwiseClone();
        copy.diameter = diameter.Copy();
        copy.hitterStats = hitterStats.Copy();

        var stats = new List<IStat>();
        copy.CollectStats(stats);
        foreach (var stat in stats)
            stat.Recalculate(module.Modifiers);
        return copy;
    }

    // Fired from where it goes off, credited to the owner's module and ship. No weapon, so no kills counted for one.
    // origin: the ship it goes off at, if any (Attack.Origin).
    public Explosion Release(ModuleBase owner, Vector2 at, HitEffects effects, IHittable origin = null)
    {
        var attack = new Attack(hitterStats.Resolved(), effects, owner.ModuleDefinition, owner.Ship, null, at, 1f)
            { Origin = origin };
        Explosion instance = UnityEngine.Object.Instantiate(prefab, at, owner.transform.rotation);
        instance.Initialize(attack, diameter, detectLayer);
        return instance;
    }
}
