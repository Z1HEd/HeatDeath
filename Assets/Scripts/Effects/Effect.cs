using System;
using UnityEngine;

// What a copy for stacks or a multiplier scales (Effect.Copy). Serialized as integers: never renumber.
public enum StackScaling
{
    Strength = 0,            // Its strength: a stat modifier, a DOT's damage, an on-hit set's chance.
    Duration = 1,            // Its duration; the strength stays.
    StrengthAndDuration = 2,
    Neither = 3              // It stays as it is: a debuff whose on-hit set's chance scales instead.
}

// Applied to the ship once when added, and to its modules and appearance on every recalculation.
// Override only the hooks an effect needs.
[Serializable]
public abstract class Effect
{
    [SerializeField]
    protected ResourceStat duration = new ResourceStat(StatType.Duration,float.PositiveInfinity,0f);
    [Tooltip("What upgrade stacks (and multipliers such as an ability's strength or enemy scaling) raise on this " +
             "effect: its strength, its duration, both, or neither.")]
    [SerializeField] private StackScaling stacking = StackScaling.Strength;
    [Tooltip("Keeps its duration under the Duration modifiers of the module that hands it out (Durable Chains " +
             "lengthens Chain Grappler's lock, not the chain's closing its look is timed to). Stacking still applies.")]
    [SerializeField] private bool fixedDuration;
    // Time since it started, so an effect that wasn't copied (one saved in a prefab, or built in code) starts at its
    // full duration.
    [NonSerialized] private float elapsed;
    // The asset effect this is a copy of, so EffectManager can match copies of the same effect.
    [NonSerialized] private Effect template;

    public float Duration => duration.BaseValue;
    public bool HasFixedDuration => fixedDuration;
    public float TimeLeft => Duration - elapsed;
    public Effect Template => template ?? this;

    // Runs while the effect applies. Returns false once it has run out.
    public virtual bool Update(float delta) => Elapse(delta);

    // Only the time passes: for an on-hit effect waiting behind a stronger one in its slot.
    public bool Elapse(float delta)
    {
        elapsed += delta;
        return elapsed < Duration;
    }

    // The only way to hand out an effect: definition assets are shared and must not change at runtime.
    // The copy remembers which asset effect it comes from. Its Stacking decides what times scales.
    public Effect Copy(float times = 1f)
    {
        Effect copy = Stacked(times);
        if (stacking is StackScaling.Duration or StackScaling.StrengthAndDuration)
            copy.ModifyDuration(new StatModifier(0f, (times - 1f) * 100f));
        copy.elapsed = 0f;
        copy.template = Template;
        return copy;
    }

    // Restarts the duration without reapplying the effect.
    public void Restart() => elapsed = 0f;

    // A repeat of this effect lasts as long as the longer of the two, and changes nothing else (a DOT keeps its ticks).
    // A repeat that lasts longer than this copy's whole duration moves its start ahead of now.
    public void ExtendTo(float time)
    {
        if (time > TimeLeft)
            elapsed = Duration - time;
    }

    // An on-hit repeat landed while this one runs (EffectManager.AddHitEffect). By default it extends this one.
    public virtual void OnRepeated(Effect repeat) => ExtendTo(repeat.TimeLeft);

    // Whether carrying it as an on-hit effect makes the ship debuffed, for damage bonuses against debuffed targets.
    public virtual bool IsDebuff => true;

    // For an effect a trigger hands out that acts on another ship (RammedShipEffect): false while there's none to act
    // on, so the trigger doesn't fire or spend its cooldown.
    public virtual bool HasTarget(Ship ship) => true;

    // The factor an override scales its own strength by: times, or 1 when its Stacking leaves the strength.
    protected float StrengthTimes(float times) =>
        stacking is StackScaling.Strength or StackScaling.StrengthAndDuration ? times : 1f;

    // A copy for stacks and multipliers. The default clones the effect, which fits effects with nothing to scale.
    // Override it to scale strength by StrengthTimes(times), and IsAtLeastAsStrongAs with it. Effects holding
    // effects pass times on, so each nested one follows its own Stacking.
    protected virtual Effect Stacked(float times)
    {
        var copy = (Effect)MemberwiseClone();
        copy.duration = duration.Copy();
        return copy;
    }

    public virtual bool IsApplicableTo(ModuleDefinition definition) => false;
    public virtual void ApplyToModule(ModuleBase module) {}
    public virtual void ApplyToShip(Ship ship) {}
    public virtual void RemoveFromShip(Ship ship) {}

    // The owner ended the buff this is part of (EffectManager.EndEffects: an ability ending, a trigger's buff running
    // its length), just before it's removed. A DelayedEffect hands out its effects then.
    public virtual void OnBuffEnded(Ship ship) {}

    // Looks (VisualEffect) and ghosting: rebuilt from every active effect on each recalculation, like stats.
    public virtual void ApplyToAppearance(ShipAppearance appearance) {}

    // On-hit effects in the same slot don't stack: the strongest applies. See EffectManager.AddHitEffect.
    public virtual bool SharesSlotWith(Effect other) => other != null && other.GetType() == GetType();

    // Compared between effects that share a slot, and between copies of one effect in EffectManager. Equal strength
    // counts as true, so a repeat hit extends the effect.
    public virtual bool IsAtLeastAsStrongAs(Effect other) => true;

    // Called on each copy a module hands out (ModuleBase.EmitEffects; an upgrade's effects by the module it's bound
    // to), so an effect that deals damage can credit it and a trigger knows whose stats set its numbers.
    public virtual void OnEmittedBy(ModuleBase module) {}

    // Asked every frame for each applied effect: whether something it depends on changed since it was last applied
    // (a ship condition flipped), so the ship recalculates.
    public virtual bool ConditionChanged(Ship ship) => false;

    // Instant effects act once, in ApplyToShip, each time they're handed out, and are never kept: a repair, a blast,
    // starting the ability (see TriggerEffect).
    public virtual bool IsInstant => false;

    // Only for fresh copies. Permanent effects stay permanent.
    public void ModifyDuration(StatModifier modifier)
    {
        if (float.IsPositiveInfinity(duration.BaseValue))
            return;

        float modified = Mathf.Max(0f, (duration.BaseValue + modifier.Flat) * (1f + modifier.Percent / 100f));
        duration = new ResourceStat(duration.Type, modified, duration.MinValue);
    }
}
