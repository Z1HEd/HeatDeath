using System;
using System.Collections.Generic;
using UnityEngine;

// Instant: readies the ship's modules with these tags at once: a weapon's next shot, a burst. With a weapon whose own
// reload is too long to matter, it's exactly one shot: a sniper that fires only after it aims (the Warden's anchor,
// the Dreadnought's broadside, as their after phase). On a trigger for each ram, rams chain bursts (Juggernaut).
[Serializable]
public class InstantReloadEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();

    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module != null && module.ModuleDefinition != null && module.ModuleDefinition.MatchesAnyTag(targetTags))
                module.Reload();
    }
}
