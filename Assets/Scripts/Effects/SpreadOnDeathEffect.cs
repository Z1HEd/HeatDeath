using System;
using UnityEngine;

// Every enemy that dies with an effect of this kind on it passes it to the enemies around it: all its stacks, for their
// whole duration again (Nanite Plague). Those pass it on in turn. Purple shields block it, like any on-hit effect.
[Serializable]
public class SpreadOnDeathEffect : Effect
{
    [SerializeField] private EffectKind kind;
    [Tooltip("How far from the dead enemy it spreads, in world units.")]
    [SerializeField, Min(0f)] private float reach = 2f;

    [NonSerialized] private Ship ship;

    public override void ApplyToShip(Ship ship)
    {
        this.ship = ship;
        ShipCoreModule.OnAnyDamageTaken -= OnDamageTaken;
        ShipCoreModule.OnAnyDamageTaken += OnDamageTaken;
    }

    public override void RemoveFromShip(Ship ship) => ShipCoreModule.OnAnyDamageTaken -= OnDamageTaken;

    private void OnDamageTaken(Ship hit, DamageTaken taken)
    {
        if (!taken.Killed || hit == null || hit == ship)
            return;
        Effect spreading = hit.EffectManager.HitEffectOf(kind);
        if (spreading == null)
            return;

        int side = 1 << hit.gameObject.layer;
        foreach (IHittable near in RangeDetector.HittablesAround(hit.transform.position, reach, side))
            if (near is Ship next && next != hit && !next.BlocksControl)
                for (int i = 0; i < spreading.Stacks; i++)
                    next.EffectManager.AddHitEffect(spreading.Copy());
    }
}
