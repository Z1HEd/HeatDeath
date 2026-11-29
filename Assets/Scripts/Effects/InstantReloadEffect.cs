using System;
using System.Collections.Generic;
using UnityEngine;

// Reloads the ship's weapons with these tags at once, when added, and then ends, whatever its duration. With a
// weapon whose own reload is too long to matter, it's exactly one shot: a sniper that fires only after it aims
// (the Warden's anchor, the Dreadnought's broadside, as their after phase).
[Serializable]
public class InstantReloadEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();

    public override void ApplyToShip(Ship ship)
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module is WeaponModule weapon && weapon != null && weapon.ModuleDefinition != null
                && weapon.ModuleDefinition.MatchesAnyTag(targetTags))
                weapon.Reload();
    }

    public override bool Update(float delta) => false;
}
