using System;

// Instant: starts the player's ability, even while it recharges; one running already starts over (Bulwark's
// Unbreakable). Does nothing on ships without an ability.
[Serializable]
public class ActivateAbilityEffect : Effect
{
    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        if (ship is Player player && player.Ability != null)
            player.Ability.ForceActivate();
    }
}
