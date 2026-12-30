using System;
using UnityEngine;

// Shows a look where a hit landed that its ship blocked (Full Block). The look lights up a piece of the shield, so hits
// blocked while no shields are up show nothing.
[Serializable]
public class BlockedHitLookEffect : Effect
{
    [SerializeField] private BlockedHitLook look;

    [NonSerialized] private Ship ship;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        ship.OnHitBlocked += Show;
    }

    public override void RemoveFromShip(Ship target) => target.OnHitBlocked -= Show;

    private void Show(Attack attack)
    {
        if (ship.CoreModule.ActiveShields > 0f)
            UnityEngine.Object.Instantiate(look).Show(ship, attack.From);
    }
}
