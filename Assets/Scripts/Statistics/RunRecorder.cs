using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Builds the run's record as it happens and saves it once, when the run ends. GameController owns it.
public class RunRecorder
{
    // Quit isn't saved for now (user, 2026-11-26: quit runs cluttered Runs/). It's kept for when quitting saves again:
    // GameController.OnApplicationQuit ending the wave with WaveResult.Quit and saving with Outcome.Quit.
    public enum Outcome { Died, Quit }

    private readonly RunRecord record = new RunRecord();
    private readonly RunStatistics statistics;
    private readonly float startRealTime = Time.realtimeSinceStartup;
    private readonly float startGameTime = Time.time;
    private bool saved;
    // The wave being recorded, and the run's scrap when it began.
    private WaveRecord wave;
    private float waveScrapStart;

    // In the editor, Runs/ next to Assets (outside it, so Unity doesn't import them); in builds, the app's data folder.
    public static string Folder =>
#if UNITY_EDITOR
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Runs"));
#else
        Path.Combine(Application.persistentDataPath, "Runs");
#endif

    // Null until the ship draft spawns the player, and once it's destroyed.
    private static ShipCoreModule PlayerCore
    {
        get
        {
            Player player = GameController.Instance != null ? GameController.Instance.Player : null;
            return player != null ? player.CoreModule : null;
        }
    }

    public RunRecorder(RunStatistics statistics)
    {
        record.gameVersion = Application.version;
        record.commit = ReadCommit();
        record.platform = Application.platform.ToString();
        record.startedAt = DateTime.UtcNow.ToString("o");

        this.statistics = statistics;
        statistics.OnWaveBegan += BeginWave;
        statistics.OnWaveEnded += EndWave;
    }

    public void SetShip(ShipDefinition ship) => record.ship = ship.name;

    // A picked draft, with every option it offered, named as RunRecord describes.
    public void RecordDraft(string kind, List<string> offered, string picked)
    {
        EnemySpawnController spawner = EnemySpawnController.Instance;
        record.drafts.Add(new DraftRecord
        {
            kind = kind,
            level = GameController.Instance.CurrentLevel,
            wave = spawner != null ? spawner.WaveCounter : 0,
            offered = offered,
            picked = picked,
        });
    }

    public void RecordDevShortcut(string key)
    {
        if (!record.devShortcuts.Contains(key))
            record.devShortcuts.Add(key);
    }

    private void BeginWave(StatisticsPeriod period)
    {
        EnemySpawnController spawner = EnemySpawnController.Instance;
        wave = new WaveRecord
        {
            number = spawner.WaveCounter,
            sector = spawner.SectorsStarted,
            sectorName = spawner.CurrentSectorName,
            index = spawner.CurrentWaveIndex,
            wave = spawner.CurrentWave.name,
            endless = spawner.IsEndless,
            progress = spawner.WaveProgress,
            enemyMultiplier = spawner.WaveEnemyMultiplier,
            level = GameController.Instance.CurrentLevel,
        };
        if (wave.index == 0)
            record.sectorOrder.Add(wave.sectorName);

        waveScrapStart = GameController.Instance.TotalScrap;
        ShipCoreModule core = PlayerCore;
        if (core != null)
        {
            wave.hullStart = core.CurrentHealth;
            wave.shieldsStart = core.CurrentShields;
        }
    }

    private void EndWave(StatisticsPeriod period)
    {
        if (wave == null)
            return;

        wave.duration = period.Duration;
        wave.result = period.Result.ToString();
        wave.scrap = GameController.Instance.TotalScrap - waveScrapStart;
        wave.abilityUses = period.AbilityUses;

        // A destroyed ship ends with nothing left.
        ShipCoreModule core = PlayerCore;
        wave.hullEnd = core != null ? core.CurrentHealth : 0f;
        wave.shieldsEnd = core != null ? core.CurrentShields : 0f;
        wave.lowestHull = Mathf.Min(wave.hullStart, wave.hullEnd, period.LowestHull);

        foreach (var pair in period.DealtBySource)
            wave.dealt.Add(new DealtRecord
            {
                source = pair.Key.name,
                shields = pair.Value.ShieldDamage,
                hull = pair.Value.HullDamage,
                kills = pair.Value.Kills,
            });

        foreach (var pair in period.TakenByAttacker)
            wave.taken.Add(new TakenRecord
            {
                enemy = pair.Key.Enemy,
                source = pair.Key.Source != null ? pair.Key.Source.name : null,
                shields = pair.Value.ShieldDamage,
                hull = pair.Value.HullDamage,
                hits = pair.Value.Hits,
            });

        record.waves.Add(wave);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (period.Result == WaveResult.Cleared)
            LogWave(wave);
#endif
        wave = null;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // [Stats]: one line per source, highest damage first, then the damage the player took, by attacker.
    private static void LogWave(WaveRecord wave)
    {
        float seconds = Mathf.Max(wave.duration, 0.01f);
        var report = new StringBuilder($"[Stats] Wave {wave.number}, {seconds:F1} s");

        foreach (DealtRecord dealt in wave.dealt.OrderByDescending(dealt => dealt.shields + dealt.hull))
        {
            float damage = dealt.shields + dealt.hull;
            report.Append($"\n  {dealt.source}: {damage:F0} damage ({damage / seconds:F1}/s), " +
                          $"shields {dealt.shields:F0}, hull {dealt.hull:F0}, {dealt.kills} kills");
        }

        report.Append($"\n  Taken: shields {wave.taken.Sum(taken => taken.shields):F0}, " +
                      $"hull {wave.taken.Sum(taken => taken.hull):F0}");
        foreach (TakenRecord taken in wave.taken.OrderByDescending(taken => taken.shields + taken.hull))
            report.Append($"\n    {taken.enemy ?? "?"} ({taken.source ?? "?"}): shields {taken.shields:F0}, " +
                          $"hull {taken.hull:F0}, {taken.hits} hits");

        Debug.Log(report.ToString());
    }
#endif

    // Writes the record to its own file. Later calls do nothing, so a run is saved once.
    public void Save(Outcome outcome, int finalLevel)
    {
        if (saved)
            return;
        saved = true;

        record.outcome = outcome.ToString();
        record.finalLevel = finalLevel;
        record.realSeconds = Time.realtimeSinceStartup - startRealTime;
        record.gameSeconds = Time.time - startGameTime;

        DamageTaken killer = statistics.PlayerKiller;
        if (killer.Killed)
        {
            record.killedBy = killer.AttackerKind;
            record.killedBySource = killer.Source != null ? killer.Source.name : null;
        }

        // A dying ship is destroyed only at the end of the frame, so its modules are still there.
        Player player = GameController.Instance != null ? GameController.Instance.Player : null;
        if (player != null)
            RecordBuild(player);

        // Nothing to learn from a run that never got a ship.
        if (string.IsNullOrEmpty(record.ship))
            return;

        try
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{record.ship}.json");
            File.WriteAllText(path, JsonUtility.ToJson(record, true));
            Debug.Log($"[Run] Saved {outcome} run to {path}");
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[Run] Couldn't save the run: {exception.Message}");
        }
    }

    // Each module with slots (weapons, ship modules, the core), with its path and upgrades.
    private void RecordBuild(Player player)
    {
        UpgradeManager upgrades = player.UpgradeManager;
        foreach (ModuleBase module in player.ModuleManager.Modules)
        {
            if (module == null || module is not (WeaponModule or ShipModule or ShipCoreModule))
                continue;
            // Yamato's copy of its weapon shares the weapon's slots.
            ModuleDefinition definition = module.ModuleDefinition;
            if (record.build.Exists(entry => entry.module == definition.name))
                continue;

            EvolutionPathDefinition path = upgrades.GetPath(definition);
            var entry = new ModuleRecord { module = definition.name, path = path != null ? path.name : null };
            foreach (var pair in upgrades.Stacks)
                if (upgrades.GroupOf(pair.Key) == definition)
                    entry.upgrades.Add(new UpgradeRecord { upgrade = pair.Key.name, stacks = pair.Value });
            record.build.Add(entry);
        }
    }

    // The commit HEAD points at, read from the repository next to the project. Builds have no repository.
    private static string ReadCommit()
    {
#if UNITY_EDITOR
        try
        {
            string git = Path.Combine(Application.dataPath, "..", ".git");
            string head = File.ReadAllText(Path.Combine(git, "HEAD")).Trim();
            if (!head.StartsWith("ref: "))
                return head;

            string branch = head.Substring(5);
            string loose = Path.Combine(git, branch);
            if (File.Exists(loose))
                return File.ReadAllText(loose).Trim();

            foreach (string line in File.ReadAllLines(Path.Combine(git, "packed-refs")))
                if (line.EndsWith(" " + branch))
                    return line.Substring(0, line.IndexOf(' '));
        }
        catch (Exception)
        {
            // No repository, or one laid out differently: the record just has no commit.
        }
#endif
        return null;
    }
}
