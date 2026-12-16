using System.Collections.Generic;
using UnityEngine;

// An attack's on-hit effects, fixed when it's made: the module's own, and the sets upgrades grant, each with its chance
// and an optional hit condition. Every hit rolls the chances again, so each ship a shot pierces or a blast catches,
// and each blast of a mine, rolls.
public sealed class HitEffects
{
    private readonly List<Effect> own;
    private readonly List<(float chance, HitCondition condition, List<Effect> effects)> granted;

    public HitEffects(List<Effect> own, List<(float chance, HitCondition condition, List<Effect> effects)> granted)
    {
        this.own = own;
        this.granted = granted;
    }

    // One hit's effects on its target: the own ones, and each granted set whose condition holds and that passes its
    // roll. The target copies each one.
    public IEnumerable<Effect> Roll(Attack attack, IHittable target) =>
        Roll(condition => condition.Holds(attack, target));

    // The same without a hit (Chain Grappler's chain, RammedShipEffect): a set with a hit condition has nothing to check,
    // so it doesn't apply.
    public IEnumerable<Effect> Roll() => Roll(_ => false);

    private IEnumerable<Effect> Roll(System.Func<HitCondition, bool> holds)
    {
        foreach (var effect in own)
            yield return effect;
        foreach (var (chance, condition, effects) in granted)
            if ((condition == null || holds(condition)) && Random.value < chance)
                foreach (var effect in effects)
                    yield return effect;
    }
}
