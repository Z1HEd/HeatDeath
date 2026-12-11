using System;
using UnityEngine;

// Hits fired from at least this distance of the ship that owns the stat or is hit, measured from where the shot left
// its weapon: on an on-hit set, long shots (Far Shot). Damage over time and hazard zones count as fired from close by.
[Serializable]
public class FiredBeyondCondition : HitCondition
{
    [SerializeField] private float range = 6f;

    public override bool Holds(in Hit hit, Ship owner) =>
        owner != null && Vector2.Distance(hit.FiredFrom, owner.transform.position) >= range;
}
