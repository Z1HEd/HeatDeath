using System;
using UnityEngine;

// Shows a look on the ship while it's there, and does nothing else: a stun's sparks, a slow's smoke, a buff's thruster
// colour. Gameplay effects carry no looks: a kind of debuff lists one next to them (EffectKind), and a buff lists one
// with the same duration. Effects with the same prefab share one instance of it.
[Serializable]
public class VisualEffect : Effect
{
    [SerializeField] private StatusVisual prefab;

    public override void ApplyToAppearance(ShipAppearance appearance) => appearance.Show(prefab, this);
}
