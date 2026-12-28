using System;
using System.Collections.Generic;
using UnityEngine;

// Instant: a blast around the ship, hitting the enemies it reaches (Shield Burst, Shockwave). The module that hands
// it out sets its numbers with all its modifiers (damage, diameter) and adds the on-hit effects upgrades grant it.
[Serializable]
public class ExplodeEffect : Effect
{
    [SerializeField] private Explosion blastPrefab;
    [Tooltip("The blast's diameter, under the module's Blast Diameter modifiers.")]
    [SerializeField, Min(0.01f)] private float diameter = 1f;
    [Tooltip("What the blast hits with, under the module's modifiers. A percent of each target's max hull is a " +
             "modifier with a hit condition on the module (a built-in effect).")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's blasts.")]
    [SerializeField] private int detectLayer = 9;
    [Tooltip("Applied to the ships the explosion hits.")]
    [SerializeReference, SubclassSelector] private List<Effect> hitEffects = new();
    [Tooltip("Optional. Flung from the ship to each target the blast hits, unless its purple shields blocked the " +
             "hit's effects (Chain Field's chains).")]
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
        // Its stats belong to a shared definition, so they're resolved into a copy. It goes off at the ship (Origin).
        Vector2 at = ship.transform.position;
        var attack = new Attack(hitterStats.ResolvedUnder(module.Modifiers), module.EmitHitEffects(hitEffects),
            module.ModuleDefinition, module.Ship, null, at, 1f, ship);
        Explosion blast = UnityEngine.Object.Instantiate(blastPrefab, at, module.transform.rotation);
        blast.Initialize(attack, module.Resolve(StatType.BlastDiameter, diameter, 0.01f), detectLayer);
        if (hitLook != null)
            blast.OnHit += target => FlingTo(ship, target);
    }

    private void FlingTo(Ship from, IHittable target)
    {
        if (from == null || target.BlocksControl)
            return;
        UnityEngine.Object.Instantiate(hitLook).Launch(from.transform, target.transform);
    }
}
