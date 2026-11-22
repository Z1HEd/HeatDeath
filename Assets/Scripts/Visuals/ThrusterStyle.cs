using UnityEngine;

// On a StatusVisual prefab: how the ship's thruster fire looks while the look is on the ship (a buff's colour, a slow's
// smoke). Styles can't combine, so the newest look with one wins. ShipAppearance switches by emitting from fresh copies
// of the original thrusters, each styled by Apply; the previous ones stop emitting and their particles fade out as they
// were, so nothing already emitted changes.
[RequireComponent(typeof(StatusVisual))]
public abstract class ThrusterStyle : MonoBehaviour
{
    // Styles a fresh copy of one of the ship's original thrusters.
    public abstract void Apply(ParticleSystem thruster);
}
