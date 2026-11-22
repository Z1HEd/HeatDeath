using UnityEngine;

// On a StatusVisual prefab: recolours the ship's thruster fire while the look is on the ship (see ThrusterStyle).
public class ThrusterColor : ThrusterStyle
{
    [SerializeField] private ParticleSystem.MinMaxGradient color;

    public override void Apply(ParticleSystem thruster)
    {
        var overLifetime = thruster.colorOverLifetime;
        overLifetime.color = color;
    }
}
