using System.Collections.Generic;

// One upgrade draft being put together. UpgradeDraftService draws it, and the player's effects shape it with what's
// public here: how many options there are and how likely each rarity is before the draw (UpgradeManager.OnDraftStarted),
// the options themselves after it (OnDraftDrawn).
public class UpgradeDraft
{
    private readonly UpgradeManager upgrades;
    private readonly Dictionary<(UpgradeRarity rarity, bool isNew), float> weightFactors = new();

    public UpgradeDraft(UpgradeManager upgrades) => this.upgrades = upgrades;

    // How many options are drawn. The draft screen has room for 4.
    public int OptionCount { get; set; } = 3;
    // How many upgrade drafts the player may reroll in each sector.
    public int RerollsPerSector { get; set; }
    public List<UpgradeDraftOption> Options { get; } = new();
    // The upgrades the player could take that aren't among the options.
    public List<UpgradeDefinition> NotOffered { get; } = new();

    // Makes a rarity more or less likely, for upgrades the player doesn't have yet or for those they do. Several factors
    // multiply, and a factor of 0 takes the rarity out.
    public void ScaleWeight(UpgradeRarity rarity, bool isNew, float factor) =>
        weightFactors[(rarity, isNew)] = WeightFactor(rarity, isNew) * factor;

    public float WeightFactor(UpgradeRarity rarity, bool isNew) =>
        weightFactors.TryGetValue((rarity, isNew), out float factor) ? factor : 1f;

    public void Add(UpgradeDraftOption option)
    {
        Options.Add(option);
        NotOffered.Remove(option.Upgrade);
    }

    // The upgrades of the option's module that could be offered in its place.
    public List<UpgradeDefinition> AlternativesTo(UpgradeDraftOption option)
    {
        ModuleDefinition module = option.IsEvolution ? option.Module : upgrades.GroupOf(option.Upgrade);
        return NotOffered.FindAll(upgrade => upgrades.GroupOf(upgrade) == module);
    }

    // Offers another upgrade in the option's place.
    public void Replace(UpgradeDraftOption option, UpgradeDefinition upgrade)
    {
        Options[Options.IndexOf(option)] = new UpgradeDraftOption(upgrade);
        NotOffered.Remove(upgrade);
        if (!option.IsEvolution)
            NotOffered.Add(option.Upgrade);
    }
}
