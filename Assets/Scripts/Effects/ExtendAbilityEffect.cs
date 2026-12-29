using System;
using UnityEngine;

// Instant: the player's ability lasts longer, if it's active (Extra Time: each kill while invincible). Does nothing on
// ships without an ability.
[Serializable]
public class ExtendAbilityEffect : Effect
{
    [SerializeField, Min(0f)] private float seconds = 0.5f;

    public override bool IsInstant => true;

    public override void ApplyToShip(Ship ship)
    {
        if (ship is Player player && player.Ability != null)
            player.Ability.Extend(seconds);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not ExtendAbilityEffect o || seconds >= o.seconds;

    protected override Effect Stacked(float times)
    {
        var copy = (ExtendAbilityEffect)base.Stacked(times);
        copy.seconds = seconds * StrengthTimes(times);
        return copy;
    }
}
