using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;

public class GameController : MonoBehaviour
{
    private static GameController instance;

    [SerializeField]
    private int currentLevel = 0;
    [SerializeField]
    private float currentXP = 0f;

    [Header("Level curve")]
    [Tooltip("Scrap needed to go from level 1 to 2.")]
    [SerializeField] private float baseXPPerLevel = 20f;
    [Tooltip("How much more scrap each following level needs. The cost is rounded.")]
    [SerializeField] private float xpIncreasePerLevel = 1.2f;
    [Tooltip("Level-scaled effects (StatModifierEffect.perLevel) stop growing at this level (user, F2: a round number, " +
             "a little past sector 5's end in the level plan). Upgrade descriptions name it.")]
    [SerializeField, Min(0)] private int levelScalingCap = 100;

    [Header("Module drafts")]
    [Tooltip("Levels that give a weapon draft instead of an upgrade draft. The first weapon is drafted at run start.")]
    [SerializeField] private List<int> weaponDraftLevels = new List<int> { 10, 30, 45 };
    [Tooltip("Levels that give a ship module draft instead of an upgrade draft.")]
    [SerializeField] private List<int> shipModuleDraftLevels = new List<int> { 5, 20, 35, 50 };

    [Space]
    [SerializeField]
    private GameObject gameUIPrefab;
    [SerializeField]
    private Transform playerSpawnPoint;
    
    public Action OnXPChanged;
    public Action<int> OnLevelChanged;
    // The player died. The run is already saved.
    public event Action OnRunEnded;
    // A player ship appeared: the drafted ship, or a ship rebuilt from its core's evolved prefab. Raised before its
    // build is installed, so the HUD follows it from the start.
    public event Action<Player> OnPlayerSpawned;
    
    public int CurrentLevel => currentLevel;
    // The level that level-scaled effects count: the player's, up to the cap.
    public int ScalingLevel => Mathf.Min(currentLevel, levelScalingCap);
    public float CurrentXP => currentXP;
    // All scrap gained this run, after scrap gain. Dev levels add none.
    public float TotalScrap { get; private set; }

    public float XPRequiredForNextLevel =>
        Mathf.Round(baseXPPerLevel + xpIncreasePerLevel * (Mathf.Max(currentLevel, 1) - 1));
    public float CurrentLevelProgress => currentXP / XPRequiredForNextLevel;

    // Null until the ship draft spawns it.
    public Player Player => player;
    private Player player;

    public RunStatistics Statistics { get; private set; }
    public RunRecorder Recorder { get; private set; }

    public static GameController Instance => instance;

    public bool IsWeaponDraftLevel()
    {
        return IsWeaponDraftLevel(currentLevel);
    }

    public bool IsWeaponDraftLevel(int level)
    {
        return IsDraftLevel(weaponDraftLevels, level);
    }

    public bool IsShipModuleDraftLevel(int level)
    {
        return IsDraftLevel(shipModuleDraftLevels, level);
    }

    private static bool IsDraftLevel(List<int> draftLevels, int level)
    {
        return level > 0 && draftLevels != null && draftLevels.Contains(level);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        Statistics = new RunStatistics();
        Recorder = new RunRecorder(Statistics);
    }

    private void Start()
    {
        if (gameUIPrefab != null)
            Instantiate(gameUIPrefab);
    }

    public Player SpawnPlayer(ShipDefinition shipDefinition)
    {
        if (shipDefinition == null || shipDefinition.ShipPrefab == null)
        {
            Debug.LogWarning("SpawnPlayer: ShipDefinition or its prefab is null.");
            return null;
        }

        Vector3 spawnPos = playerSpawnPoint != null ? playerSpawnPoint.position : Vector3.zero;
        Quaternion spawnRot = playerSpawnPoint != null ? playerSpawnPoint.rotation : Quaternion.identity;
        Recorder.SetShip(shipDefinition);
        return Spawn(shipDefinition.ShipPrefab, spawnPos, spawnRot);
    }

    private Player Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        player = Instantiate(prefab, position, rotation).GetComponent<Player>();
        player.OnDeath += EndRun;
        player.UpgradeManager.OnShipEvolved += RebuildPlayer;
        Statistics.TrackPlayer(player);
        OnPlayerSpawned?.Invoke(player);
        return player;
    }

    // The core evolved: the player ship is rebuilt from the path's evolved ship, with its build (weapons, ship modules,
    // every upgrade and evolution), the shares of hull and shields it had left, its place and motion, and its ability's
    // cooldown left (one in use ends and starts recharging). Everything else starts fresh, as on a new ship: debuffs,
    // running buffs, trigger cooldowns, weapon reloads (user, F2: "Essentials").
    private void RebuildPlayer(EvolutionPathDefinition path)
    {
        Player old = player;
        var weapons = new List<WeaponDefinition>(old.ModuleManager.WeaponDefinitions);
        var shipModules = new List<ShipModuleDefinition>(old.ModuleManager.ShipModuleDefinitions);
        UpgradeManager.State upgrades = old.UpgradeManager.Capture();
        float cooldownLeft = old.Ability.IsActive ? 1f : old.Ability.CooldownLeft;
        old.OnDeath -= EndRun;

        Spawn(path.EvolvedPrefab, old.transform.position, old.transform.rotation);
        player.ModuleManager.RegisterModules();
        foreach (var weapon in weapons)
            player.ModuleManager.AddWeapon(weapon);
        foreach (var shipModule in shipModules)
            player.ModuleManager.AddShipModule(shipModule);
        player.UpgradeManager.Restore(upgrades);

        // The new maxima first, so the shares are of them.
        player.EffectManager.RecalculateNow();
        player.CoreModule.SetShares(old.CoreModule.HealthFraction, old.CoreModule.ShieldFraction);
        player.Ability.SetCooldownLeft(cooldownLeft);
        player.TakeOverMotion(old);

        // Out of play at once; the object goes at the end of the frame. No physics step ran while both existed.
        old.gameObject.SetActive(false);
        Destroy(old.gameObject);
    }

    // Scrap for an enemy this attack destroyed, times the player's scrap gain for such a kill (Close Haul: one close
    // by). Without a player it counts as 1.
    public void AddScrap(float amount, Attack killer, Enemy destroyed)
    {
        if (player != null && player.CoreModule != null)
            amount *= player.CoreModule.ScrapGain(killer, destroyed);

        currentXP += amount;
        TotalScrap += amount;

        ProcessLevelUpsFromCurrentXP();
        OnXPChanged?.Invoke();
    }

    // Dev shortcut: levels without scrap, so scrap gain can't distort the count.
    public void AddLevels(int levels)
    {
        if (levels <= 0)
            return;

        currentLevel += levels;
        RaiseLevelChanged(levels);
        OnXPChanged?.Invoke();
    }

    private void RaiseLevelChanged(int levelsGained)
    {
        // Level-scaled effects (StatModifierEffect.perLevel) grow with each level.
        if (player != null)
            player.EffectManager.MarkDirty();
        OnLevelChanged?.Invoke(levelsGained);
    }

    private void ProcessLevelUpsFromCurrentXP()
    {
        int levelsGained = 0;

        while (currentXP >= XPRequiredForNextLevel)
        {
            currentXP -= XPRequiredForNextLevel;
            currentLevel++;
            levelsGained++;
        }
        
        if (levelsGained <= 0)
            return;

        RaiseLevelChanged(levelsGained);
    }

    private void EndRun()
    {
        Statistics.EndWave(WaveResult.Died);
        Recorder.Save(RunRecorder.Outcome.Died, currentLevel);
        OnRunEnded?.Invoke();
    }

    // A fresh run from the ship draft. Stopgap until the run end screen exists.
    public void RestartRun()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;

        // Its event subscription is static, so it would outlive the scene.
        Statistics?.Dispose();
    }
}