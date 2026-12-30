using System;
using System.Collections.Generic;
using UnityEngine;

// Instant: takes a percent of the whole reload off the ship's modules with these tags: a weapon's next shot, a burst,
// the ability (Ability Recharge). All of it readies them at once. With a weapon whose own reload is too long to matter,
// that's exactly one shot: a sniper that fires only after it aims (the Warden's anchor, the Dreadnought's broadside, as
// their after phase). On a trigger for each ram, rams chain bursts (Juggernaut).
[Serializable]
public class InstantReloadEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [Tooltip("Percent of the whole reload taken off. 100: ready at once.")]
    [SerializeField, Min(0f)] private float percent = 100f;

    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module != null && module.ModuleDefinition != null && module.ModuleDefinition.MatchesAnyTag(targetTags))
                module.Reload(percent / 100f);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not InstantReloadEffect o || percent >= o.percent;

    protected override Effect Stacked(float times)
    {
        var copy = (InstantReloadEffect)base.Stacked(times);
        copy.percent = percent * StrengthTimes(times);
        return copy;
    }
}
