using System;
using UnityEngine;

// Instant: kicks the ship away from where the weapon that hands it out points. On a trigger for each of the weapon's
// shots it's the shot's recoil (the Behemoth Rifle's Recoil). It's knockback like any other: resistance weakens it.
[Serializable]
public class RecoilEffect : Effect
{
    [Tooltip("Speed the ship is kicked back at, in units per second.")]
    [SerializeField, Min(0f)] private float speed = 6f;

    [NonSerialized] private WeaponModule weapon;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => weapon = giver as WeaponModule;

    public override void ApplyToShip(Ship ship)
    {
        if (weapon != null)
            ship.ApplyKnockback((weapon.transform.position - weapon.FirePoint.position).normalized, speed);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) => other is not RecoilEffect o || speed >= o.speed;

    protected override Effect Stacked(float times)
    {
        var copy = (RecoilEffect)base.Stacked(times);
        copy.speed = speed * StrengthTimes(times);
        return copy;
    }
}
