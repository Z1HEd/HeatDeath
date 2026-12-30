using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Instant: a blast around the ship, hitting the enemies it reaches (Thunder's EMP, Shield Burst). The module that hands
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
    [Tooltip("Its own bonuses, on top of its module's modifiers: Damage Flat 40 with AttackerRamming is 40% of the " +
             "ship's ramming damage (Arc Burst).")]
    [SerializeReference, SubclassSelector] private List<StatModifierEffect> builtInEffects = new();
    [Tooltip("Above 0, on a weapon with explosive shots: a smaller copy of the weapon's own blast, with this share of its " +
             "diameter and damage and no on-hit effects, instead of the numbers here (Chain Reaction).")]
    [SerializeField, Range(0f, 1f)] private float weaponShare;
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's blasts.")]
    [SerializeField] private int detectLayer = 9;
    [Tooltip("Applied to the ships the explosion hits.")]
    [SerializeReference, SubclassSelector] private List<Effect> hitEffects = new();
    [Tooltip("How strongly the on-hit effects the module is granted land: Chain Field's catches get 0.4 of what " +
             "upgrades add to the lock. Each effect's Stacking picks what it scales, so the lock stays whole. 0 leaves " +
             "them all out (Arc Burst chains nobody).")]
    [SerializeField, Range(0f, 1f)] private float grantedShare = 1f;
    [Tooltip("Optional. Flung from the ship to each target the blast hits (Payback's streams). With on-hit effects it " +
             "shows them, so it skips a target whose purple shields blocked them (Chain Field's chains).")]
    [SerializeField] private LinkLine hitLook;

    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;
    public override bool AlwaysLands => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        // A blast is credited to a module: without one it has no source to report.
        if (module == null)
        {
            Debug.LogWarning($"{ship.name}: an explosion effect needs a module to hand it out", ship);
            return;
        }
        Vector2 at = ship.transform.position;
        Explosion blast = UnityEngine.Object.Instantiate(blastPrefab, at, module.transform.rotation);
        if (weaponShare > 0f && module is ProjectileModule weapon)
            blast.Initialize(weapon.CreateAttack(at, weaponShare), weapon.BlastDiameter * weaponShare, detectLayer);
        else
            blast.Initialize(OwnAttack(ship, at), module.Resolve(StatType.BlastDiameter, diameter, 0.01f), detectLayer);
        if (hitLook != null)
            blast.OnHit += target => FlingTo(ship, target);
    }

    // Its stats belong to a shared definition, so they're resolved into a copy. It goes off at the ship (Origin).
    private Attack OwnAttack(Ship ship, Vector2 at)
    {
        StatModifiers modifiers = module.Modifiers.Copy();
        foreach (StatModifierEffect bonus in builtInEffects)
            bonus?.AddTo(modifiers);
        return new Attack(hitterStats.ResolvedUnder(modifiers), module.EmitHitEffects(hitEffects, grantedShare),
            module.ModuleDefinition, module.Ship, null, at, 1f, ship);
    }

    // By its own bonuses, then its on-hit effects, so EffectManager.SetEffects replaces an upgrade's copy when its
    // stacks change.
    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not ExplodeEffect o || (AreAtLeastAsStrong(builtInEffects, o.builtInEffects)
                                         && AreAtLeastAsStrong(hitEffects, o.hitEffects));

    // Stacks scale its own bonuses, and reach its on-hit effects, each by its own Stacking (War Cry's jam lasts longer).
    // The numbers in its Hitter Stats stay (Thunder's EMP).
    protected override Effect Stacked(float times)
    {
        var copy = (ExplodeEffect)base.Stacked(times);
        copy.builtInEffects = builtInEffects.Where(e => e != null)
            .Select(e => (StatModifierEffect)e.Copy(StrengthTimes(times))).ToList();
        copy.hitEffects = hitEffects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }

    private void FlingTo(Ship from, IHittable target)
    {
        if (from == null || (hitEffects.Count > 0 && target.BlocksControl))
            return;
        UnityEngine.Object.Instantiate(hitLook).Launch(from.transform, target.transform);
    }
}
