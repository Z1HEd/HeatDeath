using System;
using System.Collections.Generic;
using UnityEngine;

// Instant, on a locked ship (the Tether path): chains its nearest allies within reach to it. Each is pulled in and
// held near it (a Tether) for this effect's duration. Give it the lock's duration, so Duration modifiers (Durable
// Chains) lengthen both alike. Tethered ships aren't locked, but what upgrades add to the lock lands on them too, at a
// share of its strength.
[Serializable]
public class TetherEffect : Effect
{
    [Tooltip("World units from the locked ship's centre to an ally's hull. The module's ChainJumpRange modifiers " +
             "change it (Extra Tether).")]
    [SerializeField, Min(0f)] private float reach = 4f;
    [Tooltip("How many of the nearest allies are tethered. The module's ChainTargets modifiers add to it (Extra Tether).")]
    [SerializeField, Min(0)] private int count = 2;
    [Tooltip("World units the pull brings each in, stopping short of the locked ship's hull.")]
    [SerializeField, Min(0f)] private float pull = 1f;
    [Tooltip("Seconds the pull takes; it starts once the chain reaches the ally.")]
    [SerializeField, Min(0.01f)] private float pullTime = 0.2f;
    [Tooltip("How strongly upgrades' effects land on tethered ships: repairs, Weak Point, a jam's length. Each " +
             "effect's Stacking picks what it scales.")]
    [SerializeField, Range(0f, 1f)] private float upgradeShare = 0.4f;
    [Tooltip("Spans the two ships while the tether holds.")]
    [SerializeField] private LinkLine look;

    [NonSerialized] private ModuleBase giver;
    [NonSerialized] private float resolvedReach;
    [NonSerialized] private int resolvedCount;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase module)
    {
        giver = module;
        resolvedReach = module.Resolve(StatType.ChainJumpRange, reach);
        resolvedCount = Mathf.RoundToInt(module.Resolve(StatType.ChainTargets, count));
    }

    public override void ApplyToShip(Ship ship)
    {
        if (giver == null)
            return;
        foreach (Ship ally in Nearest(ship))
        {
            // Hard Pull's hit is the module's damage bonuses: none without them.
            Tether.Bind(ship, ally, pull, pullTime, Duration, Attack.FromBonuses(giver, ship.transform.position), look);
            giver.EmitGrantedHitEffects(upgradeShare, withOwn: false).LandOn(ally);
        }
    }

    // Alive, targetable, without purple shields up (they block on-hit control), and not tethered already.
    private List<Ship> Nearest(Ship centre)
    {
        Vector2 at = centre.transform.position;
        var found = new List<Ship>();
        foreach (var collider in Physics2D.OverlapCircleAll(at, resolvedReach, 1 << centre.gameObject.layer))
        {
            var ship = collider.GetComponentInParent<Ship>();
            if (ship == null || ship == centre || found.Contains(ship) || ship.IsDead || !ship.IsTargetable
                || (ship.CoreModule != null && ship.CoreModule.BlocksControl) || Tether.IsHeld(ship))
                continue;
            found.Add(ship);
        }
        found.Sort((a, b) => Vector2.Distance(at, a.transform.position)
            .CompareTo(Vector2.Distance(at, b.transform.position)));
        if (found.Count > resolvedCount)
            found.RemoveRange(resolvedCount, found.Count - resolvedCount);
        return found;
    }
}
