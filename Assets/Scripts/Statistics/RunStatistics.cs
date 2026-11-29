using System;
using System.Collections.Generic;
using UnityEngine;

// What one source (a weapon, ramming, an ability) dealt in a period.
public class SourceStatistics
{
    public float ShieldDamage;
    public float HullDamage;
    public int Kills;

    public float Damage => ShieldDamage + HullDamage;
}

// What the player took from one enemy kind's source (a weapon, or its core for ramming) in a period.
public class AttackerStatistics
{
    public float ShieldDamage;
    public float HullDamage;
    public int Hits;
}

public enum WaveResult { Cleared, Skipped, Died, Quit }

// Counts for one stretch of a run: the whole run, or one wave.
public class StatisticsPeriod
{
    private readonly Dictionary<ModuleDefinition, SourceStatistics> dealtBySource = new();
    private readonly Dictionary<(string Enemy, ModuleDefinition Source), AttackerStatistics> takenByAttacker = new();
    private readonly float startTime = Time.time;
    private float endTime = -1f;

    public IReadOnlyDictionary<ModuleDefinition, SourceStatistics> DealtBySource => dealtBySource;
    public IReadOnlyDictionary<(string Enemy, ModuleDefinition Source), AttackerStatistics> TakenByAttacker => takenByAttacker;
    public float ShieldDamageTaken { get; private set; }
    public float HullDamageTaken { get; private set; }
    // The player's hull after the worst hit; infinite while nothing hit it.
    public float LowestHull { get; private set; } = float.PositiveInfinity;
    public WaveResult Result { get; private set; }
    public int AbilityUses { get; private set; }
    // In game time, so drafts and pause don't count. Runs on until the period is closed.
    public float Duration => (endTime >= 0f ? endTime : Time.time) - startTime;

    public void Close(WaveResult result)
    {
        endTime = Time.time;
        Result = result;
    }

    // Damage the player's side dealt. Hits without a source aren't attributed.
    public void RecordDealt(DamageTaken damage)
    {
        ModuleDefinition source = damage.Source;
        if (source == null)
            return;

        if (!dealtBySource.TryGetValue(source, out SourceStatistics stats))
            dealtBySource[source] = stats = new SourceStatistics();
        stats.ShieldDamage += damage.Shields;
        stats.HullDamage += damage.Hull;
        if (damage.Killed)
            stats.Kills++;
    }

    public void RecordAbilityUse() => AbilityUses++;

    public void RecordTaken(DamageTaken damage, float hullAfter)
    {
        ShieldDamageTaken += damage.Shields;
        HullDamageTaken += damage.Hull;
        LowestHull = Mathf.Min(LowestHull, hullAfter);

        var key = (damage.AttackerKind, damage.Source);
        if (!takenByAttacker.TryGetValue(key, out AttackerStatistics stats))
            takenByAttacker[key] = stats = new AttackerStatistics();
        stats.ShieldDamage += damage.Shields;
        stats.HullDamage += damage.Hull;
        stats.Hits++;
    }
}

// Counts what happens in a run, for run statistics and dev tools. GameController owns it.
// More statistics (scrap, levels, ability uses) go on StatisticsPeriod, fed by more events.
public class RunStatistics : IDisposable
{
    public StatisticsPeriod Run { get; } = new StatisticsPeriod();
    // Null between waves.
    public StatisticsPeriod CurrentWave { get; private set; }

    // The hit that killed the player; Killed is false while it lives.
    public DamageTaken PlayerKiller { get; private set; }

    public event Action<StatisticsPeriod> OnWaveBegan;
    // Every wave ends once, with its result.
    public event Action<StatisticsPeriod> OnWaveEnded;

    public RunStatistics()
    {
        ShipCoreModule.OnAnyDamageTaken += OnDamageTaken;
    }

    public void Dispose()
    {
        ShipCoreModule.OnAnyDamageTaken -= OnDamageTaken;
    }

    // The player's own events. Its ship is destroyed with its subscriptions.
    public void TrackPlayer(Player player)
    {
        player.Ability.OnActivated += OnAbilityUsed;
    }

    private void OnAbilityUsed()
    {
        Run.RecordAbilityUse();
        CurrentWave?.RecordAbilityUse();
    }

    public void BeginWave()
    {
        // A wave still running was skipped (F3).
        EndWave(WaveResult.Skipped);
        CurrentWave = new StatisticsPeriod();
        OnWaveBegan?.Invoke(CurrentWave);
    }

    public void EndWave(WaveResult result)
    {
        if (CurrentWave == null)
            return;

        StatisticsPeriod ended = CurrentWave;
        ended.Close(result);
        CurrentWave = null;
        OnWaveEnded?.Invoke(ended);
    }

    private void OnDamageTaken(Ship ship, DamageTaken damage)
    {
        if (ship is Player && damage.Killed)
            PlayerKiller = damage;
        Record(Run, ship, damage);
        if (CurrentWave != null)
            Record(CurrentWave, ship, damage);
    }

    private static void Record(StatisticsPeriod period, Ship ship, DamageTaken damage)
    {
        if (ship is Player)
            period.RecordTaken(damage, ship.CoreModule.CurrentHealth);
        else
            period.RecordDealt(damage);
    }
}
