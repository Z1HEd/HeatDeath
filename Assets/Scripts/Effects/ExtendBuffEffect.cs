using System;
using UnityEngine;

// Instant: the running buff of the module that hands it out lasts longer: the ability's (Extra Time: each kill while
// invincible) or a ship module's (Rampage: each kill during the rage). Does nothing while none runs.
[Serializable]
public class ExtendBuffEffect : Effect
{
    [SerializeField, Min(0f)] private float seconds = 0.5f;

    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        if (module != null)
            module.ExtendBuff(seconds);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not ExtendBuffEffect o || seconds >= o.seconds;

    protected override Effect Stacked(float times)
    {
        var copy = (ExtendBuffEffect)base.Stacked(times);
        copy.seconds = seconds * StrengthTimes(times);
        return copy;
    }
}
