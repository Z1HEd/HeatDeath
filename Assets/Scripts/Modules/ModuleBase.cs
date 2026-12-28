using UnityEngine;
using System.Collections.Generic;

// The kinds of event a module counts (ModuleBase.RecordEvent), for ModuleEventCondition. Serialized as integers:
// never renumber.
public enum ModuleEvent
{
    Own = 0,  // Whatever the module counts for itself: Chain Grappler, each ship its chains take hold of.
    Shot = 1, // A weapon fired (a whole volley once).
    Kill = 2  // A weapon's hit destroyed a ship.
}

public abstract class ModuleBase: MonoBehaviour
{
    // The stats read per hit (ScalarStat.For). Modifiers with a hit condition count only on these.
    private static readonly HashSet<StatType> PerHitStats = new HashSet<StatType>
    {
        StatType.Damage, StatType.ShieldDamageMultiplier, StatType.HPDamageMultiplier, StatType.Knockback,
        StatType.ProjectileKnockback, StatType.DamageTakenMultiplier, StatType.ShieldDamageTaken,
        StatType.HullDamageTaken, StatType.Lifesteal, StatType.ShieldLifesteal,
    };
    private static readonly int EventKinds = System.Enum.GetValues(typeof(ModuleEvent)).Length;

    [SerializeField] private ModuleDefinition moduleDefinition;
    [Tooltip("Effects on this module's stats alone, whatever its tags, for as long as it exists: the Behemoth Rifle's " +
             "percent of max hull. Stat modifiers, unconditional or with a hit condition (ship conditions on them " +
             "aren't watched).")]
    [SerializeReference, SubclassSelector] private List<Effect> builtInEffects = new();

    protected Ship ship;
    public Ship Ship => ship;
    public ModuleDefinition ModuleDefinition => moduleDefinition;
    // Events this module counts, by kind, for ModuleEventCondition. A replaced module (evolution) starts again from 0.
    private int[] eventCounts;
    private float[] lastEventTimes;
    // The modifiers effects give this module's stats, rebuilt on every recalculation.
    private readonly StatModifiers currentModifiers = new StatModifiers();
    // On-hit effects that effects (upgrades) give this module, rebuilt on every recalculation like the modifiers.
    private readonly List<HitEffectsEffect> grantedHitEffects = new List<HitEffectsEffect>();
    // Effects that effects (upgrades) add to this module's buffs, rebuilt the same way.
    private readonly List<BuffEffectsEffect> grantedBuffEffects = new List<BuffEffectsEffect>();
    // Target priorities that effects (upgrades) put before a weapon's own, rebuilt the same way.
    private readonly List<TargetPriority> grantedTargetPriorities = new List<TargetPriority>();
    private readonly List<IStat> collectedStats = new List<IStat>();
    private readonly HashSet<StatType> warnedHitModifiers = new HashSet<StatType>();
    private bool warnedTrueDamage;

    protected virtual void Awake()
    {
        eventCounts = new int[EventKinds];
        lastEventTimes = new float[EventKinds];
        System.Array.Fill(lastEventTimes, float.NegativeInfinity);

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
        grantedTargetPriorities.Clear();
        foreach (var effect in effects)
            if (effect.IsApplicableTo(moduleDefinition))
                effect.ApplyToModule(this);
        foreach (var effect in builtInEffects)
            effect?.ApplyToModule(this);

        foreach (var stat in collectedStats)
            stat.Recalculate(currentModifiers);

        OnStatsChanged();
    }

    // Combines with the stat's other modifiers: flats add, percents multiply.
    public void AddModifier(StatType stat, StatModifier modifier) => currentModifiers.Add(stat, modifier);

    // A modifier that counts for each hit as much as its condition says (fully without one), or true damage. Only
    // stats read per hit count it, so on any other stat it would do nothing: that's a content error, logged once per
    // stat. So is true damage that isn't a Damage Flat, logged once: a Percent would multiply the whole damage into
    // true damage, and on another stat nothing reads it apart.
    public void AddHitModifier(StatType stat, HitCondition condition, StatModifier modifier, bool trueDamage = false)
    {
        if (!PerHitStats.Contains(stat) && warnedHitModifiers.Add(stat))
            Debug.LogWarning($"{name}: {stat} isn't read per hit, so modifiers with a hit condition do nothing on it", this);
        if (trueDamage && (stat != StatType.Damage || modifier.Percent != 0f) && !warnedTrueDamage)
        {
            warnedTrueDamage = true;
            Debug.LogWarning($"{name}: true damage is a Damage Flat; on {stat} with Percent {modifier.Percent} it " +
                             "does nothing or turns the whole damage into true damage", this);
        }
        currentModifiers.AddForHits(stat, condition, modifier, trueDamage);
    }

    // A number an effect hands out on this module's behalf (a trigger's cooldown, a repair's share), under the same
    // modifiers as the module's own stat of that type.
    public float Resolve(StatType stat, float baseValue, float minValue = 0f) =>
        currentModifiers.Get(stat).ApplyTo(baseValue, minValue);

    public StatModifiers Modifiers => currentModifiers;

    public int EventCount(ModuleEvent kind) => eventCounts[(int)kind];
    public float LastEventTime(ModuleEvent kind) => lastEventTimes[(int)kind];

    public void RecordEvent(ModuleEvent kind = ModuleEvent.Own)
    {
        eventCounts[(int)kind]++;
        lastEventTimes[(int)kind] = Time.time;
    }

    // Ready to use at once: a weapon's next shot, a burst (InstantReloadEffect). Modules without a reload ignore it.
    public virtual void Reload() {}

    // Copies effects for this module to hand out. Its Duration modifier scales the copies' durations, except fixed ones.
    public List<Effect> EmitEffects(IReadOnlyList<Effect> templates, float times = 1f)
    {
        StatModifier durationModifier = currentModifiers.Get(StatType.Duration);

        var result = new List<Effect>(templates.Count);
        foreach (var template in templates)
        {
            if (template == null)
                continue;

            Effect copy = template.Copy(times);
            if (!copy.HasFixedDuration)
                copy.ModifyDuration(durationModifier);
            copy.OnEmittedBy(this);
            result.Add(copy);
        }
        return result;
    }

    public void GrantHitEffects(HitEffectsEffect granted) => grantedHitEffects.Add(granted);

    public void GrantTargetPriorities(IEnumerable<TargetPriority> granted) => grantedTargetPriorities.AddRange(granted);
    protected IReadOnlyList<TargetPriority> GrantedTargetPriorities => grantedTargetPriorities;

    // Copies for one attack: the module's own on-hit effects (times the strength) plus the granted sets with their
    // chances, which each hit rolls.
    public HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float times = 1f)
    {
        var granted = new List<HitEffects.Set>(grantedHitEffects.Count);
        AddGrantedSets(granted);
        return new HitEffects(EmitEffects(own, times), granted);
    }

    // The same, plus one more set rolled at its own chance: a weapon's built-in chance effect (Ball Lightning's slow).
    protected HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float extraChance, IReadOnlyList<Effect> extra)
    {
        var granted = new List<HitEffects.Set>(grantedHitEffects.Count + 1)
            { new HitEffects.Set(extraChance, null, EmitEffects(extra)) };
        AddGrantedSets(granted);
        return new HitEffects(EmitEffects(own), granted);
    }

    // Each set upgrades grant, its effects copied for one attack. Its source is the upgrade's asset effect, whatever
    // the stacks, so a ship immune to it stays immune when the stacks change.
    private void AddGrantedSets(List<HitEffects.Set> granted)
    {
        foreach (var set in grantedHitEffects)
            granted.Add(new HitEffects.Set(set.Chance, set.Condition, EmitEffects(set.Effects), set.Template,
                set.Immunity));
    }

    public void GrantBuffEffects(BuffEffectsEffect granted) => grantedBuffEffects.Add(granted);

    // Copies for one buff: the module's own effects plus those upgrades add to it, all at times the strength.
    public List<Effect> EmitBuffEffects(IReadOnlyList<Effect> own, float times)
    {
        List<Effect> result = EmitEffects(own, times);
        foreach (var granted in grantedBuffEffects)
            result.AddRange(EmitEffects(granted.Effects, times));
        return result;
    }

    // Every stat that effects can change has to be added here.
    protected virtual void CollectStats(List<IStat> stats) {}

    // Runs after effects change the stats, for work that depends on the new values.
    protected virtual void OnStatsChanged() {}
}
