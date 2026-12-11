using System.Collections.Generic;
using UnityEngine;

// What every upgrade pick grows besides the upgrade's own effect (user idea, F2, from Deadlock): a weapon's damage,
// hull, shields, or a ship-specific stat. Players see it as the "Module bonus". A module names the investment its picks
// grow, and an upgrade may name its own (core upgrades about another stat). All picks into one investment add up into
// one bonus (UpgradeManager), so picks from different modules add rather than multiply (user).
[CreateAssetMenu(fileName = "Investment", menuName = "HeatDeath/Investment")]
public class InvestmentDefinition : ScriptableObject
{
    [Tooltip("The card's number for one Common pick, in percent. Only shown: the effects hold the values.")]
    [SerializeField] private float percentPerPick = 3f;
    [Tooltip("What grows, after the number: \"Cannon damage\" shows as \"Module bonus: +3% Cannon damage\".")]
    [SerializeField] private string cardText;
    [Tooltip("For one Common pick. They're handed out with the picks as stacks, so each should scale its strength.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new List<Effect>();

    public IReadOnlyList<Effect> Effects => effects;

    // How many Common picks one pick of the upgrade counts as. A full slot is worth about the same at every rarity, so a
    // Legendary doesn't cut what a build can invest (user). A Legendary's evolved twist can't stack, so it counts as an
    // evolved slot's 6 Common picks. Infinite upgrades count 1.
    public static float PicksOf(UpgradeDefinition upgrade)
    {
        if (upgrade.IsInfinite)
            return 1f;

        switch (upgrade.Rarity)
        {
            case UpgradeRarity.Rare: return 1.4f;
            case UpgradeRarity.Epic: return 2f;
            case UpgradeRarity.Legendary: return upgrade.Role == UpgradeRole.Evolved ? 6f : 4f;
            default: return 1f;
        }
    }

    // "Module bonus: +7% max hull" for a pick that counts as the given Common picks.
    public string CardLine(float picks) => $"Module bonus: +{percentPerPick * picks:0.#}% {cardText}";
}
