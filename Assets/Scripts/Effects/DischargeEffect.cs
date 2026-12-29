using System;
using UnityEngine;

// Discharge: every enemy the ship kills, with any weapon, releases lightning at the enemies closest to it, each bolt
// true damage of a percent of the destroyed enemy's max shields, so unshielded kills release nothing (user,
// 2026-12-22). The deaths it causes discharge in turn. Its bolts look like the Tesla's discharge, and its damage counts
// as the module's that handed it out (the Tesla, which the upgrade is bound to).
[Serializable]
public class DischargeEffect : Effect
{
    [Tooltip("Percent of the destroyed enemy's max shields each bolt deals, as true damage.")]
    [SerializeField, Min(0f)] private float percentOfMaxShields = 25f;
    [Tooltip("Enemies one discharge strikes, the closest first.")]
    [SerializeField, Min(1)] private int targets = 2;
    [Tooltip("How far from the destroyed enemy its bolts reach, in world units.")]
    [SerializeField, Min(0f)] private float reach = 3f;

    [NonSerialized] private ModuleDefinition source;
    [NonSerialized] private TeslaModule.BoltLook look;
    [NonSerialized] private Ship ship;

    public override void OnEmittedBy(ModuleBase module)
    {
        source = module.ModuleDefinition;
        if (module is TeslaModule tesla)
            look = tesla.DischargeLook;
    }

    public override void ApplyToShip(Ship ship)
    {
        this.ship = ship;
        ShipCoreModule.OnAnyDamageTaken -= OnDamageTaken;
        ShipCoreModule.OnAnyDamageTaken += OnDamageTaken;
    }

    public override void RemoveFromShip(Ship ship) => ShipCoreModule.OnAnyDamageTaken -= OnDamageTaken;

    private void OnDamageTaken(Ship hit, DamageTaken taken)
    {
        if (!taken.Killed || taken.Attacker != ship || ship == null || hit == null)
            return;
        float damage = hit.MaxShields * percentOfMaxShields / 100f;
        if (damage <= 0f)
            return;

        // The enemies around it on its own side, closest first. Fired from where it died. The one that died isn't
        // destroyed yet while its hit finishes, nor are earlier links of the chain, so ships out of hull are skipped.
        Vector2 at = hit.transform.position;
        int struck = 0;
        foreach (IHittable target in RangeDetector.HittablesAround(at, reach, 1 << hit.gameObject.layer))
        {
            if (struck >= targets)
                break;
            if (ReferenceEquals(target, hit) || target.IsDead || target.HullShare <= 0f)
                continue;

            look.Show(hit.transform, target);
            target.TakeHit(Attack.TrueDamage(damage, source, ship, at));
            struck++;
        }
    }
}
