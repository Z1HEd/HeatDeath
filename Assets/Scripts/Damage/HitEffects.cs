using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

// An attack's on-hit effects, fixed when it's made: the module's own, and the sets upgrades grant, each with its chance
// and an optional hit condition. Every hit rolls the chances again, so each ship a shot pierces or a blast catches,
// and each blast of a mine, rolls.
public sealed class HitEffects
{
    // One set an upgrade grants (HitEffectsEffect), as copies for one attack.
    public sealed class Set
    {
        public readonly float Chance;
        public readonly HitCondition Condition;
        public readonly List<Effect> Effects;

        public Set(float chance, HitCondition condition, List<Effect> effects)
        {
            Chance = chance;
            Condition = condition;
            Effects = effects;
        }
    }

    private readonly List<Effect> own;
    private readonly List<Set> granted;

    public HitEffects(List<Effect> own, List<Set> granted)
    {
        this.own = own;
        this.granted = granted;
    }

    // How long the longest of the module's own lasts, which every hit lands: a blast's look can stay that long.
    public float LongestDuration
    {
        get
        {
            float longest = 0f;
            foreach (var effect in own)
                if (effect != null && !float.IsPositiveInfinity(effect.Duration))
                    longest = Math.Max(longest, effect.Duration);
            return longest;
        }
    }

    // One hit's effects on its target: the own ones, and each granted set whose condition holds and that passes its
    // roll. The target copies each one.
    public IEnumerable<Effect> Roll(Attack attack, IHittable target) =>
        Roll(condition => condition.Holds(attack, target));

    // The same without a hit (Chain Grappler's chain, RammedShipEffect): a set with a hit condition has nothing to check,
    // so it doesn't apply.
    public IEnumerable<Effect> Roll() => Roll(_ => false);

    // Puts them on a ship without a hit: a chain going on from a locked ship to another (a jump, a tether).
    public void LandOn(Ship target)
    {
        foreach (var effect in Roll())
            if (effect != null)
                target.EffectManager.AddHitEffect(effect.Copy());
    }

    private IEnumerable<Effect> Roll(Func<HitCondition, bool> holds)
    {
        foreach (var effect in own)
            yield return effect;
        foreach (var set in granted)
        {
            if ((set.Condition != null && !holds(set.Condition)) || Random.value >= set.Chance)
                continue;
            foreach (var effect in set.Effects)
                yield return effect;
        }
    }
}
