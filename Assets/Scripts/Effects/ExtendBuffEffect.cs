using System;
using UnityEngine;

// Instant: something running on the ship lasts longer. Either the buff of the module that hands it out: the ability's
// (Extra Time: each kill while invincible) or a ship module's (Rampage: each kill during the rage). Or the ship's effects
// of one kind, whoever put them there (On the Hunt: each kill, the ambush). Does nothing while none runs.
[Serializable]
public class ExtendBuffEffect : Effect
{
    [SerializeField, Min(0f)] private float seconds = 0.5f;
    [Tooltip("Optional. Lengthens the ship's effects of this kind instead of the module's buff.")]
    [SerializeField] private EffectKind kind;

    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        if (kind != null)
            ship.EffectManager.ExtendKind(kind, seconds);
        else if (module != null)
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
