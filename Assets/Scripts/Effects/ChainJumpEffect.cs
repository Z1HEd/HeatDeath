using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Part of a lock (Jumping Chain). When it ends, or its ship dies first, the chain jumps to the nearest ally of that ship
// within reach, and the module that handed it out locks that ship as a ram would: its on-hit effects, a jump among
// them, so the chain goes on from there. What upgrades add to the lock lands at a share of its strength; the lock
// itself stays whole. A chain jumps up to Max Jumps times, never to a ship it has held (unless Return Chain adds jumps),
// nor to one any chain holds right now. Give it the lock's duration.
[Serializable]
public class ChainJumpEffect : Effect
{
    [Tooltip("World units from the held ship to the next. The module's ChainJumpRange modifiers change it (Long Chain).")]
    [SerializeField, Min(0f)] private float reach = 3f;
    [Tooltip("The module's ChainTargets modifiers add to it. With added jumps, a chain that finds no new ship goes " +
             "back to one it held (Return Chain).")]
    [SerializeField, Min(0)] private int maxJumps = 2;
    [Tooltip("How strongly upgrades' effects land after a jump: repairs, Weak Point, a jam's length. Each effect's " +
             "Stacking picks what it scales, so the lock stays whole.")]
    [SerializeField, Range(0f, 1f)] private float upgradeShare = 0.4f;
    [Tooltip("Flies from the held ship to the next as the chain jumps.")]
    [SerializeField] private LinkLine jumpLook;

    // One chain's history, shared by the locks it jumps through.
    private class Trail
    {
        public readonly HashSet<Ship> Held = new();
        public int Jumps;
        // Where its last jump came from.
        public Vector2 From;
    }

    // Ships a chain has jumped to whose lock hasn't started (it closes first), with that chain.
    private static readonly Dictionary<Ship, Trail> Arriving = new();
    // Ships any chain holds now or is closing on after a jump.
    private static readonly HashSet<Ship> HeldNow = new();

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private float resolvedReach;
    [NonSerialized] private int resolvedJumps;
    [NonSerialized] private Trail trail;
    [NonSerialized] private Ship carrier;
    [NonSerialized] private bool jumped;

    public override void OnEmittedBy(ModuleBase giver)
    {
        module = giver;
        resolvedReach = giver.Resolve(StatType.ChainJumpRange, reach);
        resolvedJumps = Mathf.RoundToInt(giver.Resolve(StatType.ChainTargets, maxJumps));
    }

    public override void ApplyToShip(Ship ship)
    {
        carrier = ship;
        bool afterJump = Arriving.Remove(ship, out trail);
        if (!afterJump)
            trail = new Trail();
        trail.Held.Add(ship);
        HeldNow.Add(ship);
        ship.OnDeath += Jump;
        // Whiplash: the chain that jumped here hits as it snaps tight. Last, since it may destroy the ship, and the
        // chain then jumps on.
        Attack hit = afterJump && module != null ? Attack.FromBonuses(module, trail.From) : null;
        if (hit != null)
            ship.TakeHit(hit);
    }

    public override void RemoveFromShip(Ship ship) => Jump();

    private void Jump()
    {
        if (jumped || carrier == null)
            return;
        jumped = true;
        carrier.OnDeath -= Jump;
        HeldNow.Remove(carrier);
        if (trail.Jumps >= resolvedJumps || module == null || module.Ship == null || module.Ship.IsDead)
            return;

        Vector2 from = carrier.transform.position;
        Ship next = Nearest(from, heldBefore: false);
        if (next == null && resolvedJumps > maxJumps)
            next = Nearest(from, heldBefore: true);
        if (next == null)
            return;

        trail.Jumps++;
        trail.From = from;
        Arriving[next] = trail;
        HeldNow.Add(next);
        module.EmitGrantedHitEffects(upgradeShare).LandOn(next);
        if (jumpLook != null)
            UnityEngine.Object.Instantiate(jumpLook).Launch(from, next.transform);
    }

    // The nearest of the held ship's allies in reach that this chain can take, among those it never held or those it
    // held before: alive, targetable, without purple shields up (they block every on-hit effect), and held by no chain.
    private Ship Nearest(Vector2 from, bool heldBefore)
    {
        // Ships destroyed while a chain was closing on them.
        HeldNow.RemoveWhere(ship => ship == null);
        foreach (var gone in Arriving.Keys.Where(ship => ship == null).ToList())
            Arriving.Remove(gone);

        Ship nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (var collider in Physics2D.OverlapCircleAll(from, resolvedReach, 1 << carrier.gameObject.layer))
        {
            var ship = collider.GetComponentInParent<Ship>();
            if (ship == null || ship == carrier || ship.IsDead || !ship.IsTargetable
                || (ship.CoreModule != null && ship.CoreModule.BlocksControl)
                || trail.Held.Contains(ship) != heldBefore || HeldNow.Contains(ship))
                continue;
            float distance = Vector2.Distance(from, ship.transform.position);
            if (distance < nearestDistance)
            {
                nearest = ship;
                nearestDistance = distance;
            }
        }
        return nearest;
    }
}
