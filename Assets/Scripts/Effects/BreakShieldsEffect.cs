using System;

// Instant: breaks the ship's own shields, so everything that waits for them to break goes off (Shield Bomb). A trigger
// doesn't fire for it while no shields are up. List it after the effects that read the shields it breaks.
[Serializable]
public class BreakShieldsEffect : Effect
{
    public override bool IsInstant => true;

    public override bool HasTarget(Ship ship) => ship.CoreModule.ActiveShields > 0f;

    public override void ApplyToShip(Ship ship) => ship.CoreModule.BreakShields();
}
