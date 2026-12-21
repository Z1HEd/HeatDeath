using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// An attack's on-hit effects, fixed when it's made: the module's own, and the sets upgrades grant, each with its chance
// and an optional hit condition. Every hit rolls the chances again, so each ship a shot pierces or a blast catches,
// and each blast of a mine, rolls.
public sealed class HitEffects
{
    // One set an upgrade grants (HitEffectsEffect), as copies for one attack. Source is the upgrade's set, the same for
    // every stack count; Immunity how long after its effects end a ship it landed on ignores it (0: never).
    public sealed class Set
    {
        public readonly float Chance;
        public readonly HitCondition Condition;
        public readonly List<Effect> Effects;
        public readonly object Source;
        public readonly float Immunity;

        public Set(float chance, HitCondition condition, List<Effect> effects, object source = null, float immunity = 0f)
        {
            Chance = chance;
            Condition = condition;
            Effects = effects;
            Source = source;
            Immunity = immunity;
        }
    }

    private readonly List<Effect> own;
    private readonly List<Set> granted;

    public HitEffects(List<Effect> own, List<Set> granted)
    {
        this.own = own;
        this.granted = granted;
    }

    // One hit's effects on its target: the own ones, and each granted set whose condition holds, that the target isn't
    // immune to, and that passes its roll. The target copies each one.
    public IEnumerable<Effect> Roll(Attack attack, IHittable target, EffectManager targetEffects) =>
        Roll(condition => condition.Holds(attack, target), targetEffects);

    // The same without a hit (Chain Grappler's chain, RammedShipEffect): a set with a hit condition has nothing to check,
    // so it doesn't apply.
    public IEnumerable<Effect> Roll() => Roll(_ => false, null);

    private IEnumerable<Effect> Roll(System.Func<HitCondition, bool> holds, EffectManager target)
    {
        foreach (var effect in own)
            yield return effect;
        foreach (var set in granted)
        {
            if ((set.Condition != null && !holds(set.Condition)) || (target != null && target.IsImmuneTo(set.Source))
                || Random.value >= set.Chance)
                continue;
            // Immune from now until a while after its effects end, so repeats can't keep extending them.
            if (target != null && set.Immunity > 0f && set.Effects.Count > 0)
                target.MakeImmune(set.Source, set.Effects.Max(e => e.Duration) + set.Immunity);
            foreach (var effect in set.Effects)
                yield return effect;
        }
    }
}
