using System;
using System.Collections.Generic;
using UnityEngine;

// Damage over time (fire, nanites, a spiked chain): a ship carries it while it lasts, and it ticks every 0.2 s for
// everything (user, 2026-12-27: a fixed interval, no upgrade changes it), each tick a fifth of its damage per second.
// It has its own HitterStats, made once when its module hands it out: raised by that module's plain modifiers, not by
// its hit bonuses, since a tick isn't a hit (user: "hit bonuses shouldnt reach ticks"), and by its own bonuses (a
// percent of max hull). Each stack (a repeat while it runs, if it's stackable) deals as much again. Give it a finite
// duration, as every on-hit effect needs.
[Serializable]
public class DamageOverTimeEffect : Effect
{
    public const float TickInterval = 0.2f;
    // Absorbs float error, so the tick on the last moment isn't lost.
    private const float Tolerance = 1e-3f;

    [Tooltip("What it is (Fire, Nanites). One of a kind per ship, whichever module handed it out; different kinds " +
             "tick side by side.")]
    [SerializeField] private EffectKind kind;
    [Tooltip("Damage is per second; upgrade stacks multiply it. Its damage types are its own. Knockback and backstab " +
             "angle do nothing: a tick never pushes and comes from nowhere.")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("Its own bonuses, on top of its module's plain modifiers: Damage Flat 2 with TargetMaxHull and True " +
             "Damage on is 2% of the target's max hull per second as true damage. Upgrade stacks multiply them.")]
    [SerializeReference, SubclassSelector] private List<StatModifierEffect> builtInEffects = new();

    // Made when its module hands it out (OnEmittedBy); nothing ticks before. Each ship's copy has its own.
    [NonSerialized] private Attack attack;
    [NonSerialized] private Ship target;
    // Time since the last tick.
    [NonSerialized] private float sinceTick;

    // Its numbers as the module hands it out, like a weapon's shot as it fires.
    public override void OnEmittedBy(ModuleBase module)
    {
        StatModifiers modifiers = module.Modifiers.WithoutHitBonuses();
        foreach (StatModifierEffect bonus in builtInEffects)
            bonus?.AddTo(modifiers);
        attack = Attack.ForTicks(hitterStats.ResolvedUnder(modifiers), module);
    }

    public override void ApplyToShip(Ship ship) => target = ship;

    public override void RemoveFromShip(Ship ship) => target = null;

    public override bool Update(float delta)
    {
        bool ending = TimeLeft <= delta;
        for (int due = TicksIn(ref sinceTick, Mathf.Clamp(TimeLeft, 0f, delta)); due > 0 && CanTick; due--)
            Tick(Stacks);
        // Ending between ticks, it deals the share it lasted, so a longer one deals more in proportion (Spiked Chain
        // under Durable Chains: 1.3 s at 2% deals 2.6%, not the 2.4% of its six whole ticks).
        float share = ending ? PartOfTick(sinceTick) : 0f;
        if (share > 0f && CanTick)
            Tick(share * Stacks);
        return base.Update(delta);
    }

    private bool CanTick => attack != null && target != null && !target.IsDead;

    // One tick, times share (stacks, part of a tick).
    private void Tick(float share)
    {
        attack.DamageScale = TickInterval * share;
        attack.ReportHit(target, target.TakeHit(attack));
    }

    // One of a kind per ship (EffectKind). Without a kind, only copies of the same asset effect are the same.
    public override bool IsSameEffectAs(Effect other)
    {
        if (kind == null)
            return base.IsSameEffectAs(other);
        return other is DamageOverTimeEffect o && o.kind == kind;
    }

    // Different kinds never wait for each other: they tick side by side.
    public override bool SharesSlotWith(Effect other) => false;

    // By its own numbers before any module's modifiers: its damage per second, then its bonuses' flats.
    public override bool IsAtLeastAsStrongAs(Effect other)
    {
        if (other is not DamageOverTimeEffect o)
            return true;
        float damage = hitterStats.Damage.BaseValue, otherDamage = o.hitterStats.Damage.BaseValue;
        return damage != otherDamage ? damage > otherDamage : BonusFlats >= o.BonusFlats;
    }

    private float BonusFlats
    {
        get
        {
            float total = 0f;
            foreach (StatModifierEffect bonus in builtInEffects)
                if (bonus != null)
                    total += bonus.CurrentModifier.Flat;
            return total;
        }
    }

    // Each copy keeps its own time and its own attack, for its own target.
    protected override Effect Stacked(float times)
    {
        var copy = (DamageOverTimeEffect)base.Stacked(times);
        float strength = StrengthTimes(times);
        copy.hitterStats = strength == 1f ? hitterStats : hitterStats.DamageTimes(strength);
        copy.builtInEffects = new List<StatModifierEffect>(builtInEffects.Count);
        foreach (StatModifierEffect bonus in builtInEffects)
            if (bonus != null)
                copy.builtInEffects.Add((StatModifierEffect)bonus.Copy(strength));
        copy.attack = attack?.Copy();
        copy.sinceTick = 0f;
        return copy;
    }

    // Adds time to a carrier's clock (the time since its last tick) and returns how many ticks fall in it: one at the
    // end of each interval, the one on the last moment included, so 4 s tick 20 times. Hazard zones tick the same way.
    public static int TicksIn(ref float sinceTick, float time)
    {
        sinceTick += time;
        int due = 0;
        for (; sinceTick >= TickInterval - Tolerance; due++)
            sinceTick -= TickInterval;
        return due;
    }

    // The share of a tick a clock holds: damage over time that ends between ticks deals it, so its damage follows its
    // duration.
    private static float PartOfTick(float sinceTick) => sinceTick > Tolerance ? sinceTick / TickInterval : 0f;
}
