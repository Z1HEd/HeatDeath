using UnityEngine;
using System.Collections.Generic;

// The kinds of event a module counts (ModuleBase.RecordEvent), for ModuleEventCondition. Serialized as integers:
// never renumber.
public enum ModuleEvent
{
    Own = 0,  // Whatever the module counts for itself: a weapon, each enemy shot it destroys (Heavy Flak), or each
              // ship it hits (Leech Field, a ModuleEventEffect); an ability, each use.
    Shot = 1, // A weapon fired (a whole volley once).
    Kill = 2, // A weapon's hit destroyed a ship.
    Hit = 3   // A weapon's hit took shields or hull, killing hits included; ticks of lingering damage aren't hits.
}

public abstract class ModuleBase: MonoBehaviour
{
    // The stats read per hit (ScalarStat.For). Modifiers with a hit condition count only on these.
    private static readonly HashSet<StatType> PerHitStats = new HashSet<StatType>
    {
        StatType.Damage, StatType.ShieldDamageMultiplier, StatType.HPDamageMultiplier, StatType.Knockback,
        StatType.ProjectileKnockback, StatType.DamageTakenMultiplier, StatType.ShieldDamageTaken,
        StatType.HullDamageTaken, StatType.Lifesteal, StatType.ShieldLifesteal, StatType.XPGain,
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
        ClearGranted();
        foreach (var effect in effects)
            if (effect.IsApplicableTo(moduleDefinition))
                effect.ApplyToModule(this);
        foreach (var effect in builtInEffects)
            effect?.ApplyToModule(this);

        foreach (var stat in collectedStats)
            stat.Recalculate(currentModifiers);

        OnStatsChanged();
    }

    // Forgets what effects gave it besides modifiers, before a recalculation applies them again. A kind of module that
    // effects can give more (a weapon's target priorities) clears that too.
    protected virtual void ClearGranted()
    {
        grantedHitEffects.Clear();
        grantedBuffEffects.Clear();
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

    // Takes this share of its whole reload off what's left: a weapon's next shot, a burst, the ability. 1 readies it at
    // once (InstantReloadEffect). Modules without a reload ignore it.
    public virtual void Reload(float share) {}

    // The module's buff: an ability's, or a ship module's triggered one (a rage). Other modules have none and ignore
    // these. Starting it needs its cooldown ready (StartBuffEffect).
    public virtual void StartBuff() {}
    // Makes it last this many seconds longer while it runs (ExtendBuffEffect).
    public virtual void ExtendBuff(float seconds) {}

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

    // Copies for one attack: the module's own on-hit effects plus the granted sets (times the strength; 0 for none)
    // with their chances, which each hit rolls.
    public HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float grantedTimes = 1f)
    {
        var granted = new List<HitEffects.Set>(grantedHitEffects.Count);
        if (grantedTimes > 0f)
            AddGrantedSets(granted, grantedTimes);
        return new HitEffects(EmitEffects(own), granted);
    }

    // The same, plus one more set rolled at its own chance: a weapon's built-in chance effect (Ball Lightning's slow).
    protected HitEffects EmitHitEffects(IReadOnlyList<Effect> own, float extraChance, IReadOnlyList<Effect> extra)
    {
        var granted = new List<HitEffects.Set>(grantedHitEffects.Count + 1)
            { new HitEffects.Set(extraChance, null, EmitEffects(extra)) };
        AddGrantedSets(granted);
        return new HitEffects(EmitEffects(own), granted);
    }

    // Only the granted sets, at times the strength, for a chain going on to another ship (a jump, a tether). Without
    // its own, only what upgrades grant: Chain Grappler's lock is a set the module grants itself.
    public HitEffects EmitGrantedHitEffects(float times, bool withOwn = true)
    {
        var granted = new List<HitEffects.Set>(grantedHitEffects.Count);
        AddGrantedSets(granted, times, withOwn);
        return new HitEffects(new List<Effect>(), granted);
    }

    // Each granted set, its effects copied for one attack.
    private void AddGrantedSets(List<HitEffects.Set> granted, float times = 1f, bool withOwn = true)
    {
        foreach (var set in grantedHitEffects)
            if (withOwn || !Owns(set))
                granted.Add(new HitEffects.Set(set.Chance, set.Condition, EmitEffects(set.Effects, times)));
    }

    // Whether an effect is one the module itself gives its ship (ShipModule), not an upgrade's or an ability's buff's.
    public virtual bool Owns(Effect effect) => false;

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
