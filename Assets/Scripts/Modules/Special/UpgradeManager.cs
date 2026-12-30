using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(Ship))]
public class UpgradeManager : MonoBehaviour
{
    // Slots per module before evolution. Evolving opens one more, for its path's pool.
    public const int BaseSlots = 3;

    // The slots of one module in gameplay terms: a weapon, a ship module, or the core.
    private class SlotGroup
    {
        public readonly List<UpgradeDefinition> baseSlots = new List<UpgradeDefinition>();
        public UpgradeDefinition evolutionSlot;
        public EvolutionPathDefinition path;

        public SlotGroup Clone()
        {
            var copy = new SlotGroup { evolutionSlot = evolutionSlot, path = path };
            copy.baseSlots.AddRange(baseSlots);
            return copy;
        }
    }

    // Everything the manager holds, to give a rebuilt ship its upgrades back (core evolution; later, a loaded run).
    public class State
    {
        private readonly Dictionary<UpgradeDefinition, int> stackCounts;
        private readonly Dictionary<ModuleDefinition, SlotGroup> groups;
        private readonly Dictionary<UpgradeDefinition, UpgradeDefinition> evolvedFrom;

        internal State(UpgradeManager from)
        {
            stackCounts = new Dictionary<UpgradeDefinition, int>(from.stackCounts);
            groups = from.groups.ToDictionary(pair => pair.Key, pair => pair.Value.Clone());
            evolvedFrom = new Dictionary<UpgradeDefinition, UpgradeDefinition>(from.evolvedFrom);
        }

        // Copies again, so the manager never shares the state's collections.
        internal void CopyTo(UpgradeManager to)
        {
            to.stackCounts = new Dictionary<UpgradeDefinition, int>(stackCounts);
            to.groups = groups.ToDictionary(pair => pair.Key, pair => pair.Value.Clone());
            to.evolvedFrom = new Dictionary<UpgradeDefinition, UpgradeDefinition>(evolvedFrom);
        }
    }

    // A core evolved along a path whose evolved prefab is a ship: the ship is rebuilt from it (GameController).
    public event Action<EvolutionPathDefinition> OnShipEvolved;

    // An upgrade draft for this ship is being put together (UpgradeDraftService): before its options are drawn, and
    // after. Whatever shapes drafts does so then, with what UpgradeDraft offers.
    public event Action<UpgradeDraft> OnDraftStarted;
    public event Action<UpgradeDraft> OnDraftDrawn;
    public void AnnounceDraftStarted(UpgradeDraft draft) => OnDraftStarted?.Invoke(draft);
    public void AnnounceDraftDrawn(UpgradeDraft draft) => OnDraftDrawn?.Invoke(draft);

    private Ship ship;
    private Dictionary<UpgradeDefinition, int> stackCounts = new Dictionary<UpgradeDefinition, int>();
    // Keyed by the installed module's definition; for the core, the ship's own core.
    private Dictionary<ModuleDefinition, SlotGroup> groups = new Dictionary<ModuleDefinition, SlotGroup>();
    // Each owned evolved upgrade's base upgrade, whose exclusions it keeps.
    private Dictionary<UpgradeDefinition, UpgradeDefinition> evolvedFrom = new Dictionary<UpgradeDefinition, UpgradeDefinition>();
    // The investments whose bonus the ship has now (UpdateInvestments).
    private readonly HashSet<InvestmentDefinition> investments = new HashSet<InvestmentDefinition>();

    private void Awake()
    {
        ship = GetComponent<Ship>();
    }

    // The installed module whose slots the upgrade fills: its bound module, or the ship's core when the upgrade
    // is bound to the shared core. Null while neither is installed.
    public ModuleDefinition GroupOf(UpgradeDefinition upgrade) => ship.ModuleManager.FindInstalled(upgrade.BoundModule);

    // Whether the upgrade can be taken now. The single rule for what drafts may offer.
    public bool CanTake(UpgradeDefinition upgrade)
    {
        if (upgrade == null || upgrade.IsBannedOn(ship))
            return false;

        ModuleDefinition group = GroupOf(upgrade);
        if (group == null || upgrade.IsMaxStacks(GetStackCount(upgrade)) || HasMutuallyExclusiveUpgradeEquipped(upgrade))
            return false;

        if (HasUpgrade(upgrade))
            return true;

        SlotGroup slots = GetSlots(group);
        switch (upgrade.Role)
        {
            case UpgradeRole.Base:
                return slots.baseSlots.Count < BaseSlots;
            case UpgradeRole.Evolution:
                return slots.path != null && upgrade.EvolutionPath == slots.path && slots.evolutionSlot == null;
            // Only once the evolution slot holds a max-stack upgrade (user).
            case UpgradeRole.Infinite:
                return slots.evolutionSlot != null && slots.evolutionSlot.IsMaxStacks(GetStackCount(slots.evolutionSlot));
            default:
                return false; // An evolved upgrade comes only from evolving its base upgrade.
        }
    }

    public void AddUpgrade(UpgradeDefinition upgrade)
    {
        if (!CanTake(upgrade))
        {
            Debug.LogWarning($"Cannot add upgrade {upgrade.DisplayName}. Forgot to check CanTake()?");
            return;
        }

        if (!HasUpgrade(upgrade))
            FillSlot(upgrade);

        stackCounts[upgrade] = GetStackCount(upgrade) + 1;
        UpdateRelatedEffects(upgrade);
        UpdateInvestments();
    }

    // Infinite upgrades take no slot.
    private void FillSlot(UpgradeDefinition upgrade)
    {
        SlotGroup slots = GetSlots(GroupOf(upgrade));
        if (upgrade.Role == UpgradeRole.Base)
            slots.baseSlots.Add(upgrade);
        else if (upgrade.Role == UpgradeRole.Evolution)
            slots.evolutionSlot = upgrade;
    }

    public void ClearAll()
    {
        foreach (var upgrade in stackCounts.Keys)
            ship.EffectManager.ClearEffects(upgrade);
        foreach (var investment in investments)
            ship.EffectManager.ClearEffects(investment);

        investments.Clear();
        stackCounts.Clear();
        groups.Clear();
        evolvedFrom.Clear();
    }

    public State Capture() => new State(this);

    // Takes over a captured state on a ship whose weapons and ship modules are installed already: evolved weapons and
    // ship modules are swapped for their evolved prefabs, and every upgrade's effects start.
    public void Restore(State state)
    {
        ClearAll();
        state.CopyTo(this);

        foreach (var pair in groups)
            if (pair.Value.path != null && !pair.Value.path.EvolvesShip)
                ship.ModuleManager.ReplaceModule(pair.Key, pair.Value.path.EvolvedPrefab);
        foreach (var upgrade in stackCounts.Keys)
            UpdateRelatedEffects(upgrade);
        UpdateInvestments();
    }

    // The upgrade is the effects' source, so the new copies replace those of the old stack count. The module it's
    // bound to hands them out, so a trigger among them runs there (Unbreakable on the core).
    private void UpdateRelatedEffects(UpgradeDefinition upgrade)
    {
        int stacks = stackCounts[upgrade];
        ModuleBase giver = ship.ModuleManager.FindInstance(upgrade.BoundModule);
        var copies = new List<Effect>();
        foreach (var effect in upgrade.Effects)
        {
            Effect copy = effect.Copy(stacks);
            if (giver != null)
                copy.OnEmittedBy(giver);
            copies.Add(copy);
        }
        ship.EffectManager.SetEffects(upgrade, copies);
    }

    // Every upgrade pick also grows its investment, the Module bonus: each stack by its rarity
    // (InvestmentDefinition.PicksOf). Evolving grows none (user). All picks into one investment add up into one bonus,
    // owned by the investment, so picks from different modules add rather than multiply (user).
    private void UpdateInvestments()
    {
        var picks = new Dictionary<InvestmentDefinition, float>();
        foreach (var pair in stackCounts)
            Invest(picks, pair.Key.Investment, pair.Value * InvestmentDefinition.PicksOf(pair.Key));

        foreach (var investment in investments)
            if (!picks.ContainsKey(investment))
                ship.EffectManager.ClearEffects(investment);
        investments.Clear();

        foreach (var pair in picks)
        {
            var copies = pair.Key.Effects.Where(effect => effect != null).Select(effect => effect.Copy(pair.Value)).ToList();
            ship.EffectManager.SetEffects(pair.Key, copies);
            investments.Add(pair.Key);
        }
    }

    private static void Invest(Dictionary<InvestmentDefinition, float> picks, InvestmentDefinition investment, float count)
    {
        if (investment == null)
            return;
        picks.TryGetValue(investment, out float before);
        picks[investment] = before + count;
    }

    public int GetStackCount(UpgradeDefinition upgrade)
    {
        return stackCounts.TryGetValue(upgrade, out int count) ? count : 0;
    }

    // Every owned upgrade and its stacks.
    public IReadOnlyDictionary<UpgradeDefinition, int> Stacks => stackCounts;

    public bool HasUpgrade(UpgradeDefinition upgrade)
    {
        return GetStackCount(upgrade) > 0;
    }

    // Modules that haven't evolved, have paths, and hold max-stack upgrades in all base slots.
    public List<ModuleDefinition> GetGroupsReadyToEvolve()
    {
        var ready = new List<ModuleDefinition>();
        foreach (var pair in groups)
        {
            SlotGroup slots = pair.Value;
            if (slots.path == null && pair.Key.EvolutionPaths.Count > 0
                && slots.baseSlots.Count == BaseSlots
                && slots.baseSlots.TrueForAll(upgrade => upgrade.IsMaxStacks(GetStackCount(upgrade))))
                ready.Add(pair.Key);
        }
        return ready;
    }

    // Opens the 4th slot for the path's pool, evolves the slotted upgrades, and unlocks the module's infinite upgrade.
    // A weapon or ship module is replaced by the path's evolved prefab. A core's evolved prefab is a whole ship, so the
    // ship itself is rebuilt from it, with this manager's state (OnShipEvolved).
    public void Evolve(ModuleDefinition group, EvolutionPathDefinition path)
    {
        if (path == null || !group.EvolutionPaths.Contains(path))
        {
            Debug.LogWarning($"{group.DisplayName} has no evolution path {(path != null ? path.DisplayName : "null")}");
            return;
        }

        SlotGroup slots = GetSlots(group);
        slots.path = path;
        if (!path.EvolvesShip)
            ship.ModuleManager.ReplaceModule(group, path.EvolvedPrefab);
        EvolveUpgrades(slots);
        UpdateInvestments();
        if (path.EvolvesShip)
            OnShipEvolved?.Invoke(path);
    }

    // Each slotted upgrade with an evolved form turns into it, keeping its slot and stacks.
    private void EvolveUpgrades(SlotGroup slots)
    {
        for (int i = 0; i < slots.baseSlots.Count; i++)
        {
            UpgradeDefinition upgrade = slots.baseSlots[i];
            UpgradeDefinition evolved = upgrade.EvolvedForm;
            if (evolved == null)
                continue;

            stackCounts[evolved] = stackCounts[upgrade];
            stackCounts.Remove(upgrade);
            ship.EffectManager.ClearEffects(upgrade);
            evolvedFrom[evolved] = upgrade;
            slots.baseSlots[i] = evolved;
            UpdateRelatedEffects(evolved);
        }
    }

    public int GetUsedBaseSlots(ModuleDefinition group) => GetSlots(group).baseSlots.Count;

    // The upgrades in the module's base slots, in pick order.
    public IReadOnlyList<UpgradeDefinition> GetBaseSlots(ModuleDefinition group) => GetSlots(group).baseSlots;

    // The path the module evolved along, or null.
    public EvolutionPathDefinition GetPath(ModuleDefinition group) => GetSlots(group).path;

    private SlotGroup GetSlots(ModuleDefinition group)
    {
        if (!groups.TryGetValue(group, out SlotGroup slots))
            groups[group] = slots = new SlotGroup();
        return slots;
    }

    private bool HasMutuallyExclusiveUpgradeEquipped(UpgradeDefinition upgrade)
    {
        foreach (var owned in stackCounts.Keys)
        {
            if (Excludes(owned, upgrade)
                || (evolvedFrom.TryGetValue(owned, out UpgradeDefinition original) && Excludes(original, upgrade)))
                return true;
        }

        return false;
    }

    private static bool Excludes(UpgradeDefinition a, UpgradeDefinition b) =>
        a.IsMutuallyExclusiveWith(b) || b.IsMutuallyExclusiveWith(a);
}
