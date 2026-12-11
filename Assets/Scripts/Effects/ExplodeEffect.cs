using System;
using System.Collections.Generic;
using UnityEngine;

// Instant: a blast around the ship, hitting the enemies it reaches (Shield Burst, Shockwave). The module that hands
// it out sets its numbers with its modifiers (damage, diameter) and adds the on-hit effects upgrades grant it.
[Serializable]
public class ExplodeEffect : Effect
{
    [SerializeField] private ExplosionStats explosion = new ExplosionStats();
    [Tooltip("Applied to the ships the explosion hits.")]
    [SerializeReference, SubclassSelector] private List<Effect> hitEffects = new();
    [Tooltip("Optional. Flung from the ship to each ship the blast hits, unless its purple shields blocked the hit's " +
             "effects (Chain Field's chains).")]
    [SerializeField] private LinkLine hitLook;

    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        // A blast is credited to a module: without one it has no source to report.
        if (module == null)
        {
            Debug.LogWarning($"{ship.name}: an explosion effect needs a module to hand it out", ship);
            return;
        }
        Explosion blast = explosion.ResolvedBy(module).Release(module, ship.transform.position,
            module.EmitHitEffects(hitEffects));
        if (hitLook != null)
            blast.OnShipHit += target => FlingTo(ship, target);
    }

    private void FlingTo(Ship from, Ship target)
    {
        if (from == null || (target.CoreModule != null && target.CoreModule.BlocksControl))
            return;
        UnityEngine.Object.Instantiate(hitLook).Launch(from.transform, target.transform);
    }
}
