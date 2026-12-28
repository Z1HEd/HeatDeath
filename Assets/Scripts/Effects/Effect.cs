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
    [Tooltip("Each repeat while it runs adds a stack, up to Max Stacks, and its strength counts once per stack: a " +
             "repeat hit for an on-hit effect (a mark), the owner handing it out again for one an owner holds (a " +
             "trigger firing again: Spin-Up Motor). When it runs out, every stack goes, unless they fade one by one. " +
             "Effects with a strength read Stacks (stat modifiers so far). Not the same as upgrade stacks (Stacking).")]
    [SerializeField] private bool isStackable;
    [SerializeField, Min(1)] private int maxStacks = 5;
    [Tooltip("Stackable only: when its duration runs out it loses one stack and starts again, until the last one " +
             "goes, so the stacks wind down one by one.")]
    [SerializeField] private bool stacksFadeOneByOne;
    [Tooltip("Makes the ship debuffed while it carries it as an on-hit effect, for bonuses against debuffed targets " +
             "(Exploit). Off for marks.")]
    [SerializeField] private bool isDebuff = true;
    // Stacks beyond the first, added by repeats.
    [NonSerialized] private int extraStacks;
    // Time since it started, so an effect that wasn't copied (one saved in a prefab, or built in code) starts at its
    // full duration.
    [NonSerialized] private float elapsed;
    // The asset effect this is a copy of, so EffectManager can match copies of the same effect.
    [NonSerialized] private Effect template;

    public float Duration => duration.BaseValue;
    public bool HasFixedDuration => fixedDuration;
    public float TimeLeft => Duration - elapsed;
    // Until the last stack goes: stacks that fade one by one each last the whole duration after this one.
    public float TotalTimeLeft => TimeLeft + (stacksFadeOneByOne ? extraStacks * Duration : 0f);
    public Effect Template => template ?? this;
    // 1, or more for a stackable effect repeated while it runs.
    public int Stacks => 1 + extraStacks;

    // Runs while the effect applies. Returns false once it has run out.
    public virtual bool Update(float delta) => Elapse(delta);

    // Only the time passes: for an on-hit effect waiting behind a stronger one in its slot. Stacks that fade one by
    // one lose one each time the duration runs out.
    public bool Elapse(float delta)
    {
        elapsed += delta;
        while (stacksFadeOneByOne && extraStacks > 0 && elapsed >= Duration)
        {
            extraStacks--;
            elapsed -= Duration;
        }
        return elapsed < Duration;
    }

    // One more stack, if it's stackable and below its max. Returns whether it got one.
    public bool AddStack()
    {
        if (!isStackable || Stacks >= maxStacks)
            return false;
        extraStacks++;
        return true;
    }

    // The only way to hand out an effect: definition assets are shared and must not change at runtime.
    // The copy remembers which asset effect it comes from. Its Stacking decides what times scales.
    public Effect Copy(float times = 1f)
    {
        Effect copy = Stacked(times);
        if (stacking is StackScaling.Duration or StackScaling.StrengthAndDuration)
            copy.ModifyDuration(new StatModifier(0f, (times - 1f) * 100f));
        copy.elapsed = 0f;
        copy.extraStacks = 0;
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

    // An on-hit repeat landed while this one runs (EffectManager.AddHitEffect): one at most as strong. By default it
    // extends this one, and adds a stack if it's stackable.
    public virtual void OnRepeated(Effect repeat)
    {
        ExtendTo(repeat.TimeLeft);
        AddStack();
    }

    // Replacing an older copy of the same effect (a stronger one hit): it keeps the stacks the old one built.
    public void TakeStacksFrom(Effect old)
    {
        if (isStackable)
            extraStacks = Mathf.Min(old.extraStacks, maxStacks - 1);
    }

    // Whether another on-hit effect is this one on a ship, so it replaces or extends it (EffectManager.AddHitEffect):
    // a copy of the same asset effect. Damage over time also counts one of its kind (EffectKind).
    public virtual bool IsSameEffectAs(Effect other) => other != null && other.Template == Template;

    // Whether carrying it as an on-hit effect makes the ship debuffed, for damage bonuses against debuffed targets.
    public virtual bool IsDebuff => isDebuff;

    // For an effect a trigger hands out that acts on another ship (RammedShipEffect): false while there's none to act
    // on, so the trigger doesn't fire or spend its cooldown.
    public virtual bool HasTarget(Ship ship) => true;

    // Whether, as an on-hit effect, it also lands on a ship the hit destroys or whose purple shields block the others:
    // a blast goes off there all the same (Chain Reaction).
    public virtual bool AlwaysLands => false;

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
