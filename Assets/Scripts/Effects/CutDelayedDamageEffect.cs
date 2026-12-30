using System;
using UnityEngine;

// Instant: takes a percent off every hit still waiting to land on the ship (DelayedDamageEffect). Numbing Rage: each
// kill.
[Serializable]
public class CutDelayedDamageEffect : Effect
{
    [SerializeField, Range(0f, 100f)] private float percent = 25f;

    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        foreach (DelayedDamageEffect hit in ship.EffectManager.Running<DelayedDamageEffect>())
            hit.Cut(percent);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not CutDelayedDamageEffect o || percent >= o.percent;

    protected override Effect Stacked(float times)
    {
        var copy = (CutDelayedDamageEffect)base.Stacked(times);
        copy.percent = percent * StrengthTimes(times);
        return copy;
    }
}
