using System;
using UnityEngine;

// Changes how likely upgrades of some rarities are in the player's drafts: Rare and rarer ones more likely (Lucky
// Finds), or no new Commons at all (No Junk).
[Serializable]
public class RarityWeightEffect : Effect
{
    [Tooltip("From this rarity up to Highest, both included.")]
    [SerializeField] private UpgradeRarity lowest = UpgradeRarity.Rare;
    [SerializeField] private UpgradeRarity highest = UpgradeRarity.Legendary;
    [Tooltip("How much more likely, in percent. -100: never.")]
    [SerializeField, Min(-100f)] private float percent = 25f;
    [Tooltip("Upgrades the player already has stay as likely to stack as before.")]
    [SerializeField] private bool onlyNew;

    public override void ApplyToShip(Ship ship) => ship.UpgradeManager.OnDraftStarted += ScaleWeights;

    public override void RemoveFromShip(Ship ship) => ship.UpgradeManager.OnDraftStarted -= ScaleWeights;

    private void ScaleWeights(UpgradeDraft draft)
    {
        float factor = Mathf.Max(0f, 1f + percent / 100f);
        for (UpgradeRarity rarity = lowest; rarity <= highest; rarity++)
        {
            draft.ScaleWeight(rarity, true, factor);
            if (!onlyNew)
                draft.ScaleWeight(rarity, false, factor);
        }
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not RarityWeightEffect o || Mathf.Abs(percent) >= Mathf.Abs(o.percent);

    protected override Effect Stacked(float times)
    {
        var copy = (RarityWeightEffect)base.Stacked(times);
        copy.percent = percent * StrengthTimes(times);
        return copy;
    }
}
