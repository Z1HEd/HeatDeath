#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only checks of upgrade and evolution content. Runs from the menu, and whenever drafts load in the editor.
public static class UpgradeValidation
{
    [MenuItem("HeatDeath/Validate Upgrades")]
    private static void RunFromMenu()
    {
        if (Run(Resources.LoadAll<UpgradeDefinition>("Upgrades")) == 0)
            Debug.Log("Upgrade validation: no problems.");
    }

    // Logs a warning per problem and returns how many there were.
    public static int Run(IReadOnlyList<UpgradeDefinition> upgrades)
    {
        var problems = new List<string>();
        ModuleDefinition[] modules = Resources.LoadAll<ModuleDefinition>("");

        // Every player ship's own core, and the shared cores they build on.
        var shipCores = new HashSet<ModuleDefinition>();
        foreach (var shipDefinition in Resources.LoadAll<ShipDefinition>("Ships"))
        {
            // On a child, as Ship finds it.
            var core = shipDefinition.ShipPrefab != null ? shipDefinition.ShipPrefab.GetComponentInChildren<ShipCoreModule>(true) : null;
            if (core == null || core.ModuleDefinition == null)
                problems.Add($"{shipDefinition.name}: its prefab has no core definition");
            else if (shipCores.Add(core.ModuleDefinition) && core.ModuleDefinition.BaseDefinition == null)
                problems.Add($"{core.ModuleDefinition.name}: no base core, so {shipDefinition.name} never sees shared core upgrades");
        }
        var sharedCores = new HashSet<ModuleDefinition>(shipCores.Select(c => c.BaseDefinition).Where(b => b != null));
        bool IsCore(ModuleDefinition definition) => shipCores.Contains(definition) || sharedCores.Contains(definition);

        foreach (var module in modules)
        {
            if (module.BaseDefinition != null && !shipCores.Contains(module))
                problems.Add($"{module.name}: only a ship's core may have a base definition");
            foreach (var path in module.EvolutionPaths)
                CheckPath(module, path, IsCore(module), problems);
        }

        // Every pick grows a Module bonus, so every drafted module names an investment.
        foreach (var module in Resources.LoadAll<ModuleDefinition>("Weapons").Concat(Resources.LoadAll<ModuleDefinition>("ShipModules"))
                                        .Concat(shipCores))
            if (module.Investment == null)
                problems.Add($"{module.name}: no investment, so its picks grow no Module bonus");

        foreach (var listings in modules.SelectMany(m => m.EvolutionPaths.Where(p => p != null).Select(p => (module: m, path: p)))
                                        .GroupBy(entry => entry.path).Where(g => g.Count() > 1))
            problems.Add($"{listings.Key.name}: listed by {string.Join(", ", listings.Select(e => e.module.name))}");

        var infiniteCounts = new Dictionary<ModuleDefinition, int>();
        foreach (var upgrade in upgrades)
        {
            ModuleDefinition bound = upgrade.BoundModule;
            if (bound == null)
            {
                problems.Add($"{upgrade.name}: no bound module");
                continue;
            }

            if (!(bound is WeaponDefinition || bound is ShipModuleDefinition || IsCore(bound)))
                problems.Add($"{upgrade.name}: bound to {bound.name}; bind it to a weapon, a ship module, a ship's core, or the shared core");
            if (upgrade.Investment == null)
                problems.Add($"{upgrade.name}: grows no Module bonus; give it or {bound.name} an investment");
            if (!upgrade.IsInfinite && upgrade.MaxStacks < 1)
                problems.Add($"{upgrade.name}: max stacks below 1");
            foreach (var banned in upgrade.BannedShips.Where(banned => !shipCores.Contains(banned)))
                problems.Add($"{upgrade.name}: bans {(banned != null ? banned.name : "nothing")}; list the ships' own cores");

            if (upgrade.Role == UpgradeRole.Evolution)
            {
                if (upgrade.EvolutionPath == null)
                    problems.Add($"{upgrade.name}: evolution upgrade without a path");
                else if (!bound.EvolutionPaths.Contains(upgrade.EvolutionPath))
                    problems.Add($"{upgrade.name}: path {upgrade.EvolutionPath.name} isn't listed on {bound.name}");
            }
            else if (upgrade.EvolutionPath != null)
                problems.Add($"{upgrade.name}: has a path but isn't an evolution upgrade");

            UpgradeDefinition evolved = upgrade.EvolvedForm;
            if (evolved != null)
            {
                if (upgrade.Role != UpgradeRole.Base)
                    problems.Add($"{upgrade.name}: only base upgrades have an evolved form");
                if (evolved.Role != UpgradeRole.Evolved)
                    problems.Add($"{upgrade.name}: its evolved form {evolved.name} needs the Evolved role");
                if (evolved.BoundModule != bound)
                    problems.Add($"{upgrade.name}: its evolved form {evolved.name} must be bound to {bound.name} too");
                if (evolved.MaxStacks < upgrade.MaxStacks)
                    problems.Add($"{upgrade.name}: its evolved form {evolved.name} has fewer max stacks, so the stacks wouldn't fit");
            }
            if (upgrade.Role == UpgradeRole.Evolved && upgrades.Count(u => u.EvolvedForm == upgrade) != 1)
                problems.Add($"{upgrade.name}: an evolved upgrade needs exactly one base upgrade in Resources/Upgrades that evolves into it");

            if (upgrade.IsInfinite)
            {
                if (IsCore(bound))
                    problems.Add($"{upgrade.name}: the core has no infinite upgrade");
                infiniteCounts[bound] = infiniteCounts.GetValueOrDefault(bound) + 1;
            }
        }
        foreach (var pair in infiniteCounts.Where(p => p.Value > 1))
            problems.Add($"{pair.Key.name}: {pair.Value} infinite upgrades, at most 1 allowed");
        // The infinite upgrade unlocks once the evolution slot holds a max-stack upgrade, so each path needs one.
        foreach (var module in infiniteCounts.Keys)
            foreach (var path in module.EvolutionPaths.Where(p => p != null && !upgrades.Any(u => u.EvolutionPath == p)))
                problems.Add($"{path.name}: no evolution upgrade, so {module.name}'s infinite upgrade never unlocks on it");

        foreach (var problem in problems)
            Debug.LogWarning($"Upgrade validation: {problem}");
        return problems.Count;
    }

    private static void CheckPath(ModuleDefinition module, EvolutionPathDefinition path, bool isCore,
        List<string> problems)
    {
        if (path == null)
        {
            problems.Add($"{module.name}: empty evolution path entry");
            return;
        }

        // A core's path is a whole player ship, rebuilt with the build. Its core keeps the definition, so the core's
        // upgrades carry over.
        if (isCore)
        {
            Player evolvedShip = path.EvolvedPrefab != null ? path.EvolvedPrefab.GetComponent<Player>() : null;
            ShipCoreModule evolvedCore = evolvedShip != null ? evolvedShip.GetComponentInChildren<ShipCoreModule>() : null;
            if (evolvedShip == null)
                problems.Add($"{path.name}: a core's path needs an evolved player ship prefab");
            else if (evolvedCore == null || evolvedCore.ModuleDefinition != module)
                problems.Add($"{path.name}: the evolved ship's core must keep {module.name}'s definition, so upgrades carry over");
            return;
        }

        ModuleBase evolved = path.EvolvedPrefab != null ? path.EvolvedPrefab.GetComponent<ModuleBase>() : null;
        if (evolved == null)
            problems.Add($"{path.name}: no evolved prefab with a module on its root");
        else if (evolved.ModuleDefinition != module)
            problems.Add($"{path.name}: the evolved prefab must keep {module.name}'s definition, so upgrades carry over");
    }
}
#endif
