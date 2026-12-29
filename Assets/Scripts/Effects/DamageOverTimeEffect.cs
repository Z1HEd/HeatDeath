using System;
using System.Collections.Generic;
using UnityEngine;

// Damage over time, part of an EffectKind (Fire, Nanites, SpikedChain): it ticks every 0.2 s for everything (user,
// 2026-12-27: a fixed interval, no upgrade changes it), each tick a fifth of its damage per second.
// It has its own HitterStats, made once when its module hands it out: raised by that module's plain modifiers, not by
// its hit bonuses, since a tick isn't a hit (user: "hit bonuses shouldnt reach ticks"), and by its own bonuses (a
// percent of the ship's ramming damage). Each stack (a repeat while it runs, if its StatusEffect is stackable) deals as much again.
[Serializable]
public class DamageOverTimeEffect : Effect
{
    public const float TickInterval = 0.2f;
    // Absorbs float error, so the tick on the last moment isn't lost.
    private const float Tolerance = 1e-3f;

    [Tooltip("Damage is per second; the kind's strength multiplies it. Its damage types are its own. Knockback and " +
             "backstab angle do nothing: a tick never pushes and comes from nowhere.")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("Its own bonuses, on top of its module's plain modifiers: Damage Flat 1 with " +
             "AttackerRamming is 1% of the ship's ramming damage per second. The kind's strength multiplies them.")]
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
        // under Durable Chains: 1.3 s at 10 per second deal 13, not the 12 of its six whole ticks).
        float share = ending ? PartOfTick(sinceTick) : 0f;
        if (share > 0f && CanTick)
            Tick(share * Stacks);
        return base.Update(delta);
    }

    // Part of a trigger's buff (Shield Fuel's drain), it's removed on its last moment, before its last tick: it deals
    // that one here.
    public override void OnBuffEnded(Ship ship)
    {
        float share = PartOfTick(sinceTick);
        if (share > 0f && CanTick)
            Tick(share * Stacks);
    }

    private bool CanTick => attack != null && target != null && !target.IsDead;

    // One tick, times share (stacks, part of a tick).
    private void Tick(float share)
    {
        attack.DamageScale = TickInterval * share;
        attack.ReportHit(target, target.TakeHit(attack));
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
