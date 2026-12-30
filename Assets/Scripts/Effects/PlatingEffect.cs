using System;
using UnityEngine;

// Kills build plates, and each plate blocks one hit whole (Scrap Plating). Kills while it holds all the plates it can
// don't count toward the next one.
[Serializable]
public class PlatingEffect : Effect
{
    [SerializeField, Min(1)] private int killsPerPlate = 8;
    [SerializeField, Min(1)] private int maxPlates = 1;

    [NonSerialized] private Ship ship;
    [NonSerialized] private int plates;
    // The ship's kill count that the next plate counts from.
    [NonSerialized] private int countedFrom;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        countedFrom = ship.KillCount;
        ship.OnHitLanding += BlockHit;
    }

    public override void RemoveFromShip(Ship target) => target.OnHitLanding -= BlockHit;

    public override void TakeOverFrom(Effect old)
    {
        var before = (PlatingEffect)old;
        plates = before.plates;
        countedFrom = before.countedFrom;
    }

    public override bool Update(float delta)
    {
        while (plates < maxPlates && ship.KillCount - countedFrom >= killsPerPlate)
        {
            plates++;
            countedFrom += killsPerPlate;
        }
        if (plates == maxPlates)
            countedFrom = ship.KillCount;
        return base.Update(delta);
    }

    private void BlockHit(IncomingHit hit)
    {
        if (plates == 0 || hit.Blocked)
            return;
        plates--;
        hit.Block();
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not PlatingEffect o || maxPlates >= o.maxPlates;

    protected override Effect Stacked(float times)
    {
        var copy = (PlatingEffect)base.Stacked(times);
        copy.maxPlates = Mathf.RoundToInt(maxPlates * StrengthTimes(times));
        return copy;
    }
}
