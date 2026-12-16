using System;
using UnityEngine;

// Shows a look on the ship while it's there, and does nothing else: a stun's sparks, a slow's smoke, a buff's thruster
// colour. Gameplay effects carry no looks, so a debuff or buff lists one next to them, with the same duration.
[Serializable]
public class VisualEffect : Effect
{
    [SerializeField] private StatusVisual prefab;

    public StatusVisual Prefab => prefab;

    public override void ApplyToAppearance(ShipAppearance appearance) => appearance.Show(prefab);

    // Looks never wait behind each other: every one shows, and effects with the same prefab share one instance of it.
    public override bool SharesSlotWith(Effect other) => false;

    // A look changes nothing, so only the effects it goes with make the target debuffed: Chain Grappler's chain closing
    // before the lock doesn't.
    public override bool IsDebuff => false;
}
