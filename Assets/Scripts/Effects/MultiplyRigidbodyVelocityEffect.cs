using System;
using UnityEngine;

// Multiplies the ship's velocity once: a stun's sudden stop.
[Serializable]
public class MultiplyRigidbodyVelocityEffect : Effect
{
    [SerializeField]
    private float multiplier;

    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        ship.ScaleVelocity(multiplier);
    }

    protected override Effect Stacked(float times)
    {
        var copy = (MultiplyRigidbodyVelocityEffect)base.Stacked(times);
        copy.multiplier = Mathf.Pow(multiplier, StrengthTimes(times));
        return copy;
    }
}
