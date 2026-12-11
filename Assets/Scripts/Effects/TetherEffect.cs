using System;
using System.Collections.Generic;
using UnityEngine;

// Instant, on a locked ship (the Tether path): chains its nearest allies within reach to it. Each is pulled in and
// held near it (a Tether) for this effect's duration, with the module's TetherPulls (Echoing Pull) as extra pulls.
// Give it the lock's duration, so Duration modifiers (Durable Chains) lengthen both alike. Tethered ships get no lock
// and no add-ons, but each counts as an event of the module that handed it out (ModuleBase.RecordEvent: Chain Repairs).
[Serializable]
public class TetherEffect : Effect
{
    [Tooltip("World units from the locked ship's centre to an ally's hull.")]
    [SerializeField, Min(0f)] private float reach = 4f;
    [Tooltip("How many of the nearest allies are tethered.")]
    [SerializeField, Min(0)] private int count = 2;
    [Tooltip("World units the first pull brings each in, stopping short of the locked ship's hull.")]
    [SerializeField, Min(0f)] private float pull = 1f;
    [Tooltip("World units each extra pull (TetherPulls on the module) brings it in.")]
    [SerializeField, Min(0f)] private float echoPull = 0.5f;
    [Tooltip("Seconds from the start of one pull to the start of the next.")]
    [SerializeField, Min(0f)] private float echoInterval = 0.25f;
    [Tooltip("Seconds each pull takes; the first starts once the chain reaches the ally.")]
    [SerializeField, Min(0f)] private float pullTime = 0.2f;
    [Tooltip("Spans the two ships while the tether holds.")]
    [SerializeField] private LinkLine look;

    [NonSerialized] private int echoes;
    [NonSerialized] private ModuleBase giver;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase module)
    {
        echoes = Mathf.Max(Mathf.RoundToInt(module.Resolve(StatType.TetherPulls, 0f)), 0);
        giver = module;
    }

    public override void ApplyToShip(Ship ship)
    {
        var pulls = new Tether.Pulls
        {
            First = pull, Echo = echoPull, Echoes = echoes, Interval = echoInterval, PullTime = pullTime,
        };
        foreach (Ship ally in Nearest(ship))
        {
            Tether.Bind(ship, ally, pulls, Duration, look);
            if (giver != null)
                giver.RecordEvent();
        }
    }

    // Alive, targetable, without purple shields up (they block on-hit control), and not tethered already.
    private List<Ship> Nearest(Ship centre)
    {
        Vector2 at = centre.transform.position;
        var found = new List<Ship>();
        foreach (var collider in Physics2D.OverlapCircleAll(at, reach, 1 << centre.gameObject.layer))
        {
            var ship = collider.GetComponentInParent<Ship>();
            if (ship == null || ship == centre || found.Contains(ship) || ship.IsDead || !ship.IsTargetable
                || (ship.CoreModule != null && ship.CoreModule.BlocksControl) || Tether.IsHeld(ship))
                continue;
            found.Add(ship);
        }
        found.Sort((a, b) => Vector2.Distance(at, a.transform.position)
            .CompareTo(Vector2.Distance(at, b.transform.position)));
        if (found.Count > count)
            found.RemoveRange(count, found.Count - count);
        return found;
    }
}
