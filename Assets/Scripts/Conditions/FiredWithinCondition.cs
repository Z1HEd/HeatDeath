using System;
using UnityEngine;

// Hits fired (or rams made) from within this distance of the ship that owns the stat, measured from where the shot
// left its weapon. On a resistance, that's damage from enemies close by when they fired.
[Serializable]
public class FiredWithinCondition : HitCondition
{
    [SerializeField] private float range = 3f;

    public override bool Holds(in Hit hit, Ship owner) =>
        owner != null && Vector2.Distance(hit.FiredFrom, owner.transform.position) <= range;
}
