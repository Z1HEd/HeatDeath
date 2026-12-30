using System;
using UnityEngine;

// The player's upgrade drafts have more options (Workshop), or some can be rerolled (Reroll). Several add up.
[Serializable]
public class DraftEffect : Effect
{
    [Tooltip("More options in each draft. The draft screen has room for 4 in all.")]
    [SerializeField, Min(0)] private int extraOptions;
    [SerializeField, Min(0)] private int rerollsPerSector;

    public override void ApplyToShip(Ship ship) => ship.UpgradeManager.OnDraftStarted += Improve;

    public override void RemoveFromShip(Ship ship) => ship.UpgradeManager.OnDraftStarted -= Improve;

    private void Improve(UpgradeDraft draft)
    {
        draft.OptionCount += extraOptions;
        draft.RerollsPerSector += rerollsPerSector;
    }

    public override bool IsAtLeastAsStrongAs(Effect other) => other is not DraftEffect o
        || (extraOptions >= o.extraOptions && rerollsPerSector >= o.rerollsPerSector);

    protected override Effect Stacked(float times)
    {
        var copy = (DraftEffect)base.Stacked(times);
        copy.extraOptions = Mathf.RoundToInt(extraOptions * StrengthTimes(times));
        copy.rerollsPerSector = Mathf.RoundToInt(rerollsPerSector * StrengthTimes(times));
        return copy;
    }
}
