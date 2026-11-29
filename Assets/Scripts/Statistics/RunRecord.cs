using System;
using System.Collections.Generic;

// What a finished run leaves on disk, for balancing and for run statistics in the UI. Saved as JSON by RunRecorder.
// Content is named by asset name (stable), not display name. Times are game time unless named real.
// Raise schemaVersion when a field changes meaning, so readers can tell old records apart.
[Serializable]
public class RunRecord
{
    public int schemaVersion = 1;
    public string gameVersion;
    // The checked-out commit; only known in the editor.
    public string commit;
    public string platform;
    public string startedAt;
    public float realSeconds;
    public float gameSeconds;

    public string ship;
    public string outcome;
    // The enemy that dealt the killing hit, and its weapon (or its core, for ramming).
    public string killedBy;
    public string killedBySource;
    public int finalLevel;
    // Dev shortcuts used during the run, so cheated runs can be left out.
    public List<string> devShortcuts = new List<string>();

    public List<string> sectorOrder = new List<string>();
    public List<WaveRecord> waves = new List<WaveRecord>();
    public List<DraftRecord> drafts = new List<DraftRecord>();
    public List<ModuleRecord> build = new List<ModuleRecord>();
}

[Serializable]
public class WaveRecord
{
    // Counts every wave of the run, from 1.
    public int number;
    // Sectors started, from 1, and the wave's index in its sector, from 0.
    public int sector;
    public string sectorName;
    public int index;
    public string wave;
    public bool endless;
    public float progress;
    public float enemyMultiplier;

    public int level;
    public float duration;
    public float scrap;
    public string result;
    public int abilityUses;

    public float hullStart;
    public float shieldsStart;
    public float hullEnd;
    public float shieldsEnd;
    public float lowestHull;

    public List<DealtRecord> dealt = new List<DealtRecord>();
    public List<TakenRecord> taken = new List<TakenRecord>();
}

// Damage the player's side dealt with one source in one wave.
[Serializable]
public class DealtRecord
{
    public string source;
    public float shields;
    public float hull;
    public int kills;
}

// Damage the player took from one enemy kind's source in one wave.
[Serializable]
public class TakenRecord
{
    public string enemy;
    public string source;
    public float shields;
    public float hull;
    public int hits;
}

[Serializable]
public class DraftRecord
{
    public string kind;
    public int level;
    // The wave number when it was shown; 0 before the first wave.
    public int wave;
    // Each option as its asset name; an evolution as "module>path".
    public List<string> offered = new List<string>();
    public string picked;
}

// One installed module at the end of the run: a weapon, a ship module, or the core.
[Serializable]
public class ModuleRecord
{
    public string module;
    public string path;
    public List<UpgradeRecord> upgrades = new List<UpgradeRecord>();
}

[Serializable]
public class UpgradeRecord
{
    public string upgrade;
    public int stacks;
}
