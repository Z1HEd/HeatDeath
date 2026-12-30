using System;
using System.Collections.Generic;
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
             "Effects with a strength read Stacks. Not the same as upgrade stacks (Stacking).")]
    [SerializeField] private bool isStackable;
    [SerializeField, Min(1)] private int maxStacks = 5;
    [Tooltip("Stackable only: when its duration runs out it loses one stack and starts again, until the last one " +
             "goes, so the stacks wind down one by one.")]
    [SerializeField] private bool stacksFadeOneByOne;
    // Stacks beyond the first, added by repeats.
    [NonSerialized] private int extraStacks;
    // Time since it started, so an effect that wasn't copied (one saved in a prefab, or built in code) starts at its
    // full duration.
    [NonSerialized] private float elapsed;
    // The asset effect this is a copy of, so EffectManager can match copies of the same effect.
    [NonSerialized] private Effect template;
    // The effect this is a part of (StatusEffect), whose time and stacks it goes by. None for most.
    [NonSerialized] private Effect whole;

    public float Duration => duration.BaseValue;
    public bool HasFixedDuration => fixedDuration;
    public float TimeLeft => whole?.TimeLeft ?? Duration - elapsed;
    // Until the last stack goes: stacks that fade one by one each last the whole duration after this one.
    public float TotalTimeLeft => TimeLeft + (stacksFadeOneByOne ? extraStacks * Duration : 0f);
    public Effect Template => template ?? this;
    // 1, or more for a stackable effect repeated while it runs.
    public int Stacks => whole?.Stacks ?? 1 + extraStacks;

    public void MakePartOf(Effect effect) => whole = effect;

    // Runs while the effect applies. Returns false once it has run out. Stacks that fade one by one lose one each time
    // the duration runs out.
    public virtual bool Update(float delta)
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

    // Restarts the duration without reapplying the effect. Never cuts it short: one extended beyond its whole duration
    // keeps what it has left.
    public void Restart() => elapsed = Mathf.Min(elapsed, 0f);

    // Lasts this many seconds longer.
    public void Extend(float seconds) => elapsed -= seconds;

    // An on-hit repeat landed while this one runs, exactly as strong (EffectManager.AddHitEffect). It starts its time
    // again, keeping the longer of the two (one that lasts longer than this copy's whole duration moves its start ahead
    // of now), and adds a stack if it's stackable. Returns whether it got one.
    public virtual bool OnRepeated(Effect repeat)
    {
        if (repeat.TimeLeft > TimeLeft)
            elapsed = Duration - repeat.TimeLeft;
        return AddStack();
    }

    // Replacing an older copy of the same effect (a stronger one hit): it keeps the stacks the old one built, and the
    // hit that brought it adds its own.
    public void TakeStacksFrom(Effect old)
    {
        if (isStackable)
            extraStacks = Mathf.Min(old.extraStacks + 1, maxStacks - 1);
    }

    // Just added in place of an older copy its owner had (EffectManager.SetEffects: an upgrade with more stacks). It
    // keeps what that one had built up (Scrap Plating's plates).
    public virtual void TakeOverFrom(Effect old) {}

    // What kind of effect it is on a ship (Stun, Fire), which holds at most one of each. Only a StatusEffect has one.
    public virtual EffectKind Kind => null;
    // A slow, a stun; not a mark, nor anything without a kind.
    public bool IsDebuff => Kind != null && Kind.IsDebuff;

    // Whether another on-hit effect is this one on a ship: one of its kind, or without a kind, a copy of the same asset
    // effect.
    public bool IsSameEffectAs(Effect other) => Kind != null ? other.Kind == Kind : other.Template == Template;

    // For an effect a trigger hands out that needs something to act on (RammedShipEffect a rammed ship,
    // BreakShieldsEffect shields that are up): false while there's nothing, so the trigger doesn't fire or spend its
    // cooldown.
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

    // Compared between two of the same effect (IsSameEffectAs, or copies of one asset effect in SetEffects).
    public virtual bool IsAtLeastAsStrongAs(Effect other) => true;

    public bool IsStrongerThan(Effect other) => !other.IsAtLeastAsStrongAs(this);

    // The same for effects that hold effects: the first pair that differs decides, by duration, then strength. Without
    // it, SetEffects can't tell an upgrade's copy at 2 stacks from the one at 1, and keeps the old one.
    protected static bool AreAtLeastAsStrong(IReadOnlyList<Effect> held, IReadOnlyList<Effect> others)
    {
        if (held.Count != others.Count)
            return true;

        for (int i = 0; i < held.Count; i++)
        {
            if (held[i] == null || others[i] == null)
                continue;
            if (held[i].Duration != others[i].Duration)
                return held[i].Duration > others[i].Duration;
            if (!held[i].IsAtLeastAsStrongAs(others[i]))
                return false;
        }
        return true;
    }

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
