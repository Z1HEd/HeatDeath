using UnityEngine;
using System.Collections.Generic;

public abstract class ModuleBase: MonoBehaviour
{
    [SerializeField] private ModuleDefinition moduleDefinition;

    protected Ship ship;
    public Ship Ship => ship;
    public ModuleDefinition ModuleDefinition => moduleDefinition;
    // The modifiers effects give this module's stats, rebuilt on every recalculation.
    private readonly StatModifiers currentModifiers = new StatModifiers();
    // On-hit effects that effects (upgrades) give this module, rebuilt on every recalculation like the modifiers.
    private readonly List<HitEffectsEffect> grantedHitEffects = new List<HitEffectsEffect>();
    // Effects that effects (upgrades) add to this module's buffs, rebuilt the same way.
    private readonly List<BuffEffectsEffect> grantedBuffEffects = new List<BuffEffectsEffect>();
    private readonly List<IStat> collectedStats = new List<IStat>();
    private readonly HashSet<StatType> warnedHitModifiers = new HashSet<StatType>();

    protected virtual void Awake()
    {
        CollectStats(collectedStats);
        foreach (var stat in collectedStats)
            stat.Initialize();

        ship = GetComponentInParent<Ship>();
        if (!ship)
            Debug.LogError("Module not in ship!");
    }
    protected virtual void Start()
    {
        ship.ModuleManager.AddModule(this);
        ship.EffectManager.MarkDirty();
    }

    protected virtual void OnDestroy()
    {
        ship.ModuleManager.RemoveModule(this);
    }


    public void UpdateEffects(IReadOnlyCollection<Effect> effects)
    {
        currentModifiers.Clear();
        grantedHitEffects.Clear();
        grantedBuffEffects.Clear();
        foreach (var effect in effects)
            if (effect.IsApplicableTo(moduleDefinition))
                effect.ApplyToModule(this);

        foreach (var stat in collectedStats)
            stat.Recalculate(currentModifiers);

        OnStatsChanged();
    }

    // Combines with the stat's other modifiers: flats add, percents multiply.
    public void AddModifier(StatType stat, StatModifier modifier) => currentModifiers.Add(stat, modifier);

    // A modifier that counts only for hits that meet its condition. Only a HitStat reads it, so on any other stat it
    // would do nothing: that's a content error, logged once per stat.
    public void AddHitModifier(StatType stat, HitCondition condition, StatModifier modifier)
    {
        if (!collectedStats.Exists(s => s is HitStat hitStat && hitStat.Type == stat) && warnedHitModifiers.Add(stat))
            Debug.LogWarning($"{name}: {stat} isn't read per hit, so modifiers with a hit condition do nothing on it", this);
        currentModifiers.AddForHits(stat, condition, modifier);
    }

    // Copies effects for this module to hand out. Its Duration modifier scales the copies' durations.
    protected List<Effect> EmitEffects(IReadOnlyList<Effect> templates, float times = 1f)
    {
        StatModifier durationModifier = currentModifiers.Get(StatType.Duration);

        var result = new List<Effect>(templates.Count);
        foreach (var template in templates)
        {
            if (template == null)
                continue;

            Effect copy = template.Copy(times);
            copy.ModifyDuration(durationModifier);
            copy.OnEmittedBy(this);
            result.Add(copy);
        }
        return result;
    }

    public void GrantHitEffects(HitEffectsEffect granted) => grantedHitEffects.Add(granted);

    // Copies for one shot: the module's own on-hit effects (times the strength) plus the granted sets with their
    // chances, which each hit rolls.
    protected HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float times = 1f)
    {
        var granted = new List<(float chance, List<Effect> effects)>(grantedHitEffects.Count);
        foreach (var set in grantedHitEffects)
            granted.Add((set.Chance, EmitEffects(set.Effects)));
        return new HitEffects(EmitEffects(own, times), granted);
    }

    // The same, plus one more set rolled at its own chance: a weapon's built-in chance effect (Ball Lightning's slow).
    protected HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float extraChance, IReadOnlyList<Effect> extra)
    {
        var granted = new List<(float chance, List<Effect> effects)>(grantedHitEffects.Count + 1)
            { (extraChance, EmitEffects(extra)) };
        foreach (var set in grantedHitEffects)
            granted.Add((set.Chance, EmitEffects(set.Effects)));
        return new HitEffects(EmitEffects(own), granted);
    }

    public void GrantBuffEffects(BuffEffectsEffect granted) => grantedBuffEffects.Add(granted);

    // Copies for one buff: the module's own effects plus those upgrades add to this part of it, all at times the
    // strength.
    protected List<Effect> EmitBuffEffects(IReadOnlyList<Effect> own, float times, BuffPart part = BuffPart.During)
    {
        List<Effect> result = EmitEffects(own, times);
        foreach (var granted in grantedBuffEffects)
            if (granted.Part == part)
                result.AddRange(EmitEffects(granted.Effects, times));
        return result;
    }

    // Every stat that effects can change has to be added here.
    protected virtual void CollectStats(List<IStat> stats) {}

    // Runs after effects change the stats, for work that depends on the new values.
    protected virtual void OnStatsChanged() {}
}
