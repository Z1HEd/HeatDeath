using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Kills build plates, and each plate blocks one hit whole (Scrap Plating). Kills while it holds all the plates it can
// don't count toward the next one.
[Serializable]
public class PlatingEffect : Effect
{
    [SerializeField, Min(1)] private int killsPerPlate = 8;
    [SerializeField, Min(1)] private int maxPlates = 1;
    [Tooltip("What the ship has for each plate it holds, once per plate: its look.")]
    [SerializeReference, SubclassSelector] private List<Effect> plateEffects = new();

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

    public override void RemoveFromShip(Ship target)
    {
        target.OnHitLanding -= BlockHit;
        target.EffectManager.ClearEffects(this);
    }

    public override void TakeOverFrom(Effect old)
    {
        var before = (PlatingEffect)old;
        SetPlates(before.plates);
        countedFrom = before.countedFrom;
    }

    // One set of the plates' effects for each. SetEffects keeps the sets that stay, and adds or removes the rest.
    private void SetPlates(int count)
    {
        plates = count;
        var held = new List<Effect>();
        for (int i = 0; i < plates; i++)
            held.AddRange(plateEffects.Select(effect => effect.Copy()));
        ship.EffectManager.SetEffects(this, held);
    }

    public override bool Update(float delta)
    {
        while (plates < maxPlates && ship.KillCount - countedFrom >= killsPerPlate)
        {
            SetPlates(plates + 1);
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
        SetPlates(plates - 1);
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
