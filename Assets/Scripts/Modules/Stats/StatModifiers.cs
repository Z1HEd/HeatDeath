using System.Collections.Generic;

// What effects give one module's stats, rebuilt on every recalculation: plain modifiers by stat, and modifiers with a
// hit condition, which a stat counts for each hit (ScalarStat.For).
public sealed class StatModifiers
{
    private readonly Dictionary<StatType, StatModifier> plain = new Dictionary<StatType, StatModifier>();
    private readonly List<(StatType stat, HitModifier modifier)> forHits = new List<(StatType, HitModifier)>();

    public void Clear()
    {
        plain.Clear();
        forHits.Clear();
    }

    // Combines with the stat's other plain modifiers: flats add, percents multiply.
    public void Add(StatType stat, StatModifier modifier)
    {
        plain.TryGetValue(stat, out StatModifier current);
        plain[stat] = StatModifier.Combine(current, modifier);
    }

    // Counted for each hit as much as the condition says (fully without one); true damage after every multiplier.
    public void AddForHits(StatType stat, HitCondition condition, StatModifier modifier, bool trueDamage = false) =>
        forHits.Add((stat, new HitModifier(condition, modifier, trueDamage)));

    public StatModifier Get(StatType stat)
    {
        plain.TryGetValue(stat, out StatModifier modifier);
        return modifier;
    }

    // A copy of the plain modifiers alone, for lingering damage, which isn't a hit (user: "hit bonuses shouldnt reach
    // ticks"): its carrier adds its own bonuses to it (DamageOverTimeEffect).
    public StatModifiers WithoutHitBonuses()
    {
        var copy = new StatModifiers();
        foreach (var (stat, modifier) in plain)
            copy.plain[stat] = modifier;
        return copy;
    }

    // A copy of all of them, for something that adds its own bonuses on top (ExplodeEffect).
    public StatModifiers Copy()
    {
        StatModifiers copy = WithoutHitBonuses();
        copy.forHits.AddRange(forHits);
        return copy;
    }

    // The stat's modifiers that have a hit condition, as a new array (never changed afterwards), or null for none.
    public HitModifier[] ForHits(StatType stat)
    {
        List<HitModifier> result = null;
        foreach (var (type, modifier) in forHits)
            if (type == stat)
                (result ??= new List<HitModifier>()).Add(modifier);
        return result?.ToArray();
    }
}
