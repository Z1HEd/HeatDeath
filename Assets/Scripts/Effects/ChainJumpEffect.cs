using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Part of a lock (Jumping Chain). When it ends, or its ship dies first, the chain jumps to the nearest ally of that ship
// within reach, and the module that handed it out locks that ship as a ram would: its on-hit effects (the lock and the
// upgrades' add-ons), a jump among them, so the chain goes on from there. A chain jumps up to Max Jumps
// times, never to a ship it has held, nor to one any chain holds right now. Give it the lock's duration.
[Serializable]
public class ChainJumpEffect : Effect
{
    [Tooltip("World units from the held ship to the next. The module's ChainJumpRange modifiers change it (Long Chain).")]
    [SerializeField, Min(0f)] private float reach = 3f;
    [SerializeField, Min(0)] private int maxJumps = 2;
    [Tooltip("Flies from the held ship to the next as the chain jumps.")]
    [SerializeField] private LinkLine jumpLook;

    // One chain's history, shared by the locks it jumps through.
    private class Trail
    {
        public readonly HashSet<Ship> Held = new();
        public int Jumps;
    }

    // Ships a chain has jumped to whose lock hasn't started (it closes first), with that chain.
    private static readonly Dictionary<Ship, Trail> Arriving = new();
    // Ships any chain holds now or is closing on after a jump.
    private static readonly HashSet<Ship> HeldNow = new();

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private float resolvedReach;
    [NonSerialized] private Trail trail;
    [NonSerialized] private Ship carrier;
    [NonSerialized] private bool jumped;

    // The lock's own effects make the ship debuffed; this only watches.
    public override bool IsDebuff => false;
    public override bool SharesSlotWith(Effect other) => false;

    public override void OnEmittedBy(ModuleBase giver)
    {
        module = giver;
        resolvedReach = giver.Resolve(StatType.ChainJumpRange, reach);
    }

    public override void ApplyToShip(Ship ship)
    {
        carrier = ship;
        if (!Arriving.Remove(ship, out trail))
            trail = new Trail();
        trail.Held.Add(ship);
        HeldNow.Add(ship);
        ship.OnDeath += Jump;
    }

    public override void RemoveFromShip(Ship ship) => Jump();

    private void Jump()
    {
        if (jumped || carrier == null)
            return;
        jumped = true;
        carrier.OnDeath -= Jump;
        HeldNow.Remove(carrier);
        if (trail.Jumps >= maxJumps || module == null || module.Ship == null || module.Ship.IsDead)
            return;

        Vector2 from = carrier.transform.position;
        Ship next = Nearest(from);
        if (next == null)
            return;

        trail.Jumps++;
        Arriving[next] = trail;
        HeldNow.Add(next);
        foreach (var effect in module.EmitHitEffects(Array.Empty<Effect>()).Roll())
            if (effect != null)
                next.EffectManager.AddHitEffect(effect.Copy());
        if (jumpLook != null)
            UnityEngine.Object.Instantiate(jumpLook).Launch(from, next.transform);
    }

    // The nearest of the held ship's allies in reach that this chain can take: alive, targetable, without purple shields
    // up (they block every on-hit effect), and held by no chain.
    private Ship Nearest(Vector2 from)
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
                || trail.Held.Contains(ship) || HeldNow.Contains(ship))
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
