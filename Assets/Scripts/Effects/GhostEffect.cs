using System;

// Moves the ship to the Ghost layer, which collides only with the play area's walls and isn't targeted.
[Serializable]
public class GhostEffect : Effect
{
    public override void ApplyToAppearance(ShipAppearance appearance) => appearance.MakeGhost();
}
