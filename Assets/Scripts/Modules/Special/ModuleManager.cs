using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Ship))]
public class ModuleManager : MonoBehaviour
{
    private readonly List<ModuleBase> modules = new List<ModuleBase>();
    private readonly List<WeaponDefinition> weaponDefinitions = new List<WeaponDefinition>();
    private readonly List<ShipModuleDefinition> shipModuleDefinitions = new List<ShipModuleDefinition>();

    // Every installed module, for code that runs each frame: no list is made.
    public IReadOnlyList<ModuleBase> Modules => modules;
    // The drafted weapons and ship modules, in the order they were added (Yamato's copy isn't drafted).
    public IReadOnlyList<WeaponDefinition> WeaponDefinitions => weaponDefinitions;
    public IReadOnlyList<ShipModuleDefinition> ShipModuleDefinitions => shipModuleDefinitions;
    public List<MovementModule> MovementModules => GetModules<MovementModule>();
    public List<WeaponModule> WeaponModules => GetModules<WeaponModule>();
    [SerializeField]
    protected Transform turretMounts;
    public event Action<WeaponDefinition> OnWeaponAdded;
    // The old module and its replacement, raised before the old one is destroyed.
    public event Action<ModuleBase, ModuleBase> OnModuleReplaced;

    // In Awake, so a ship rebuilt mid-frame can take its weapons back before its Start.
    private void Awake()
    {
        if (turretMounts == null)
            turretMounts = transform.Find("TurretMounts");
    }

    public void AddModule(ModuleBase module)
    {
        if (module != null && !modules.Contains(module))
            modules.Add(module);
    }

    // Registers the ship's own modules now rather than in their Start, so a ship rebuilt mid-frame (core evolution)
    // can take its build back at once.
    public void RegisterModules()
    {
        foreach (var module in GetComponentsInChildren<ModuleBase>())
            AddModule(module);
    }

    public void RemoveModule(ModuleBase module)
    {
        if (module != null && modules.Contains(module))
            modules.Remove(module);
    }

    public List<T> GetModules<T>() where T : ModuleBase
    {
        var result = new List<T>();
        foreach (var module in modules)
        {
            if (module is T typedModule)
                result.Add(typedModule);
        }
        return result;
    }


    public bool HasModule(ModuleDefinition definition)
    {
        if (definition == null) return false;
        foreach (var module in modules)
        {
            if (module != null && module.ModuleDefinition == definition)
                return true;
        }
        return false;
    }

    // The installed definition that is this one or builds on it (a ship's core on the shared core), or null.
    public ModuleDefinition FindInstalled(ModuleDefinition definition)
    {
        ModuleBase module = FindInstance(definition);
        return module != null ? module.ModuleDefinition : null;
    }

    // The first installed module with that definition or one built on it, or null.
    public ModuleBase FindInstance(ModuleDefinition definition)
    {
        if (definition == null) return null;
        foreach (var module in modules)
            if (IsInstanceOf(module, definition))
                return module;
        return null;
    }

    // Adds every installed module with that definition or one built on it to result: a weapon and Yamato's copy.
    public void FindInstances(ModuleDefinition definition, List<ModuleBase> result)
    {
        if (definition == null) return;
        foreach (var module in modules)
            if (IsInstanceOf(module, definition))
                result.Add(module);
    }

    private static bool IsInstanceOf(ModuleBase module, ModuleDefinition definition)
    {
        ModuleDefinition installed = module != null ? module.ModuleDefinition : null;
        return installed != null && (installed == definition || installed.BaseDefinition == definition);
    }

    public WeaponModule AddWeapon(WeaponDefinition definition)
    {
        foreach (Transform mount in turretMounts){
            if (mount.childCount>0) continue;
            var weapon = Instantiate(definition.WeaponPrefab, mount);
            if (!weaponDefinitions.Contains(definition)){
                GameUIController.Instance.BindWeaponButton(weapon,weaponDefinitions.Count);
                weaponDefinitions.Add(definition);
            }
            // Now rather than in its Start, like AddShipModule: upgrades bound to it may follow in the same frame.
            var module = weapon.GetComponent<WeaponModule>();
            AddModule(module);
            OnWeaponAdded?.Invoke(definition);
            return module;
        }
        Debug.LogError("Failed to add weapon: missing turret mount");
        return null;
    }

    // Swaps every installed module with this definition (a weapon and Yamato's copy of it) for an instance of
    // the prefab in the same parent. The prefab keeps the definition, so the module's upgrades apply to it too.
    public void ReplaceModule(ModuleDefinition definition, GameObject prefab)
    {
        foreach (var old in modules.FindAll(m => m != null && m.ModuleDefinition == definition))
        {
            var replacement = Instantiate(prefab, old.transform.parent).GetComponent<ModuleBase>();
            if (replacement == null)
            {
                Debug.LogError($"Replacement prefab {prefab.name} has no module");
                return;
            }

            // Now rather than in Start, like AddShipModule.
            AddModule(replacement);
            RemoveModule(old);
            OnModuleReplaced?.Invoke(old, replacement);
            Destroy(old.gameObject);
        }
    }

    // Ship modules sit on the ship root, with no mount and no HUD button.
    public ShipModule AddShipModule(ShipModuleDefinition definition)
    {
        var module = Instantiate(definition.ModulePrefab, transform).GetComponent<ShipModule>();
        if (module == null)
            Debug.LogError($"Ship module prefab for {definition.DisplayName} has no ShipModule");

        // Now rather than in its Start, so a second draft in the same frame doesn't offer it again, and a rebuilt ship
        // counts its effects (extra hull, shields) before taking over the old one's shares.
        AddModule(module);
        if (module != null)
            module.Install();
        shipModuleDefinitions.Add(definition);
        return module;
    }
}
