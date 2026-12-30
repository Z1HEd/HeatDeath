using System;
using System.Collections.Generic;
using UnityEngine;

// A chance, once per upgrade draft, that a random option becomes another upgrade of the same module and the next rarity
// (Prime Parts). Options that can't be raised (Legendaries, evolutions, no such upgrade to take) are left out of the
// roll (user: "Legendaries dont waste it").
[Serializable]
public class RaiseOptionEffect : Effect
{
    [Tooltip("In percent, per draft.")]
    [SerializeField, Range(0f, 100f)] private float chance = 20f;

    public override void ApplyToShip(Ship ship) => ship.UpgradeManager.OnDraftDrawn += Raise;

    public override void RemoveFromShip(Ship ship) => ship.UpgradeManager.OnDraftDrawn -= Raise;

    private void Raise(UpgradeDraft draft)
    {
        if (UnityEngine.Random.value * 100f >= chance)
            return;

        List<UpgradeDraftOption> raisable = draft.Options.FindAll(option => RaisedFrom(draft, option).Count > 0);
        if (raisable.Count == 0)
            return;
        UpgradeDraftOption raised = PickRandom(raisable);
        draft.Replace(raised, PickRandom(RaisedFrom(draft, raised)));
    }

    private static List<UpgradeDefinition> RaisedFrom(UpgradeDraft draft, UpgradeDraftOption option) =>
        option.IsEvolution
            ? new List<UpgradeDefinition>()
            : draft.AlternativesTo(option).FindAll(upgrade => upgrade.Rarity == option.Upgrade.Rarity + 1);

    private static T PickRandom<T>(List<T> list) => list[UnityEngine.Random.Range(0, list.Count)];

    public override bool IsAtLeastAsStrongAs(Effect other) => other is not RaiseOptionEffect o || chance >= o.chance;

    protected override Effect Stacked(float times)
    {
        var copy = (RaiseOptionEffect)base.Stacked(times);
        copy.chance = chance * StrengthTimes(times);
        return copy;
    }
}
