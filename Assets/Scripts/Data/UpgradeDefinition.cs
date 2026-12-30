using System.Collections.Generic;
using UnityEngine;
using System;

public enum UpgradeRarity
{
    Common = 0,
    Rare = 1,
    Epic = 2,
    Legendary = 3
}

public enum UpgradeRole
{
    Base = 0,       // Fills one of the module's 3 slots.
    Evolution = 1,  // Fills the 4th slot, which evolving along its path opens.
    Infinite = 2,   // Takes no slot and stacks without limit; offered only once the module evolved.
    Evolved = 3     // A base upgrade's evolved form: takes its slot and stacks when the module evolves, never offered new.
}

[CreateAssetMenu(fileName = "UpgradeDefinition", menuName = "HeatDeath/Upgrade Definition")]
[Serializable]
public class UpgradeDefinition : ScriptableObject
{
    [SerializeField] private string displayName;
    [SerializeField] private string key;
    [SerializeField, TextArea(2, 4)] private string description;
    [Tooltip("The module this upgrade is for: a weapon, a ship module, one ship's core, or the shared core for every " +
             "ship. It's offered only while that module is installed, and fills its slots.")]
    [SerializeField] private ModuleDefinition boundModule;
    [SerializeField] private UpgradeRole role;
    [Tooltip("Evolution upgrades only: the path whose 4th slot this fills.")]
    [SerializeField] private EvolutionPathDefinition evolutionPath;
    [SerializeField] private UpgradeRarity rarity;
    [Tooltip("Ignored by infinite upgrades.")]
    [SerializeField] private int maxStacks = 1;
    [Tooltip("Base upgrades only, optional: the Evolved upgrade this turns into when its module evolves, keeping " +
             "its slot and stacks. It has more max stacks or a twist to the effect.")]
    [SerializeField] private UpgradeDefinition evolvedForm;
    [SerializeField] private List<UpgradeDefinition> mutuallyExclusiveWith = new List<UpgradeDefinition>();
    [Tooltip("Optional: ships it's never offered on, by their own cores (evolved ships keep them): Shield Bomb on " +
             "Yamato, which has no ability to use.")]
    [SerializeField] private List<ModuleDefinition> bannedShips = new List<ModuleDefinition>();
    [Tooltip("Optional: what each pick of this upgrade grows (its Module bonus) instead of its module's, for core " +
             "upgrades about another stat.")]
    [SerializeField] private InvestmentDefinition investment;

    [SerializeReference] [SubclassSelector] private List<Effect> effects = new List<Effect>();

    public string DisplayName => displayName;
    public string Key => key;
    public string Description => description;
    public ModuleDefinition BoundModule => boundModule;
    public UpgradeRole Role => role;
    public EvolutionPathDefinition EvolutionPath => evolutionPath;
    public UpgradeRarity Rarity => rarity;
    public int MaxStacks => maxStacks;
    public UpgradeDefinition EvolvedForm => evolvedForm;
    public bool IsInfinite => role == UpgradeRole.Infinite;
    public IReadOnlyList<Effect> Effects => effects;
    public InvestmentDefinition Investment =>
        investment != null || boundModule == null ? investment : boundModule.Investment;

    public IReadOnlyList<UpgradeDefinition> MutuallyExclusiveWith => mutuallyExclusiveWith;

    public bool IsMutuallyExclusiveWith(UpgradeDefinition other)
    {
        if (other == null || other == this)
            return false;

        return mutuallyExclusiveWith.Contains(other);
    }

    public IReadOnlyList<ModuleDefinition> BannedShips => bannedShips;

    public bool IsBannedOn(Ship ship) => bannedShips.Contains(ship.CoreModule.ModuleDefinition);

    public bool IsMaxStacks(int currentCount)
    {
        if (IsInfinite)
            return false;

        return currentCount >= maxStacks;
    }
}
