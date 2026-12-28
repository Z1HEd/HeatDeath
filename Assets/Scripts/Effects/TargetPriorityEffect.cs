using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Puts target priorities before the own ones of the weapons it targets, so an upgrade changes what they pick (Shield
// Hunter: shields up first, switching when its target's shields break).
[Serializable]
public class TargetPriorityEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("In order, before the weapon's own.")]
    [SerializeReference, SubclassSelector] private List<TargetPriority> priorities = new List<TargetPriority>();

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        definition != null && definition.MatchesAnyTag(targetTags);

    public override void ApplyToModule(ModuleBase module)
    {
        if (module is WeaponModule weapon)
            weapon.GrantTargetPriorities(priorities.Where(priority => priority != null));
    }
}
