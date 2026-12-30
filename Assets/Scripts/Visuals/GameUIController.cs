using UnityEngine;
using UnityEngine.UIElements;
using System;
using System.Collections.Generic;
using System.Linq;

public class GameUIController : MonoBehaviour
{
    public static GameUIController Instance { get; private set; }

    private const string RarityClassCommon = "upgrade-option-common";
    private const string RarityClassRare = "upgrade-option-rare";
    private const string RarityClassEpic = "upgrade-option-epic";
    private const string RarityClassLegendary = "upgrade-option-legendary";

    [SerializeField] private UIDocument uiDocument;

    private Player player;
    private UpgradeManager upgradeManager;
    private UpgradeDraftService upgradeDraftService;
    private ModuleDraftService<WeaponDefinition> weaponDraftService;
    private ModuleDraftService<ShipModuleDefinition> shipModuleDraftService;
    private ShipDraftService shipDraftService;

    private List<ShipDefinition> currentShipOptions = new List<ShipDefinition>();
    private readonly List<WeaponDefinition> currentWeaponOptions = new List<WeaponDefinition>();
    private readonly List<ShipModuleDefinition> currentShipModuleOptions = new List<ShipModuleDefinition>();
    private List<UpgradeDraftOption> currentOptions = new List<UpgradeDraftOption>();

    private VisualElement healthFill;
    // The end of healthFill that delayed damage will take (Numbing Rage).
    private VisualElement healthWaiting;
    // The stretch after healthFill that repairs already on their way will fill (Quick Patch, Spare Parts).
    private VisualElement healthToCome;
    private VisualElement shieldFill;
    private Label healthText;
    private Label shieldText;
    private VisualElement xpFill;
    private Label xpText;
    private Label levelText;
    private Label waveText;
    private Label pausedText;
    private VisualElement upgradePanel;
    private Label upgradeHeader;
    private Button[] optionButtons;
    private Button rerollButton;
    public UICooldownDurationOverlay[] weaponButtonOverlays;
    public UICooldownDurationOverlay abilityButtonOverlay;
    // The weapon each weapon button shows.
    private WeaponModule[] boundWeapons;
    private Action[] optionHandlers;

    private int pendingShipDrafts;
    private int pendingUpgradeDrafts;
    private int pendingWeaponDrafts;
    private int pendingShipModuleDrafts;
    // Upgrade drafts waiting until there are enough (Payday), on top of the pending ones.
    private int savedUpgradeDrafts;
    // The rerolls used in the sector they were last used in.
    private int rerollsUsed;
    private int rerollSector;
    private bool runOver;

    // The share of the game area the HUD leaves free for ships, like a camera viewport: (0, 0) is the bottom left.
    // Only the bottom HUD counts: the top one (wave, level, pause) is see-through.
    public Rect FreeArea { get; private set; } = new Rect(0f, 0f, 1f, 1f);
    private VisualElement bottomHud;

    private void Awake()
    {
        BindRefferences();
        FitToPillarbox();
        Pillarbox.AreaChanged += FitToPillarbox;
        optionHandlers = new Action[optionButtons.Length];
        for (int i = 0; i < optionButtons.Length; i++)
        {
            int index = i;
            optionHandlers[i] = () => OnUpgradeOptionClicked(index);
            if (optionButtons[i] != null)
                optionButtons[i].clicked += optionHandlers[i];
        }

        SetUpgradeOverlayVisible(false);

        shipDraftService = new ShipDraftService();
        upgradeDraftService = new UpgradeDraftService();
        weaponDraftService = new ModuleDraftService<WeaponDefinition>("Weapons");
        shipModuleDraftService = new ModuleDraftService<ShipModuleDefinition>("ShipModules");

        GameController.Instance.OnXPChanged += UpdateXPBar;
        GameController.Instance.OnLevelChanged += UpdateLevelText;
        GameController.Instance.OnLevelChanged += StartDraftSequence;
        GameController.Instance.OnRunEnded += ShowRunOver;
        GameController.Instance.OnPlayerSpawned += BindPlayer;
        EnemySpawnController.Instance.OnWaveChanged += UpdateWaveText;

        UpdateXPBar();
        UpdateLevelText(0);

        pendingShipDrafts = 1;
        pendingWeaponDrafts = 1;
        ShowNextDraftOrResume();
    }

    private void OnDestroy()
    {
        Pillarbox.AreaChanged -= FitToPillarbox;
    }

    // Keeps the UI inside the game area, off the bars.
    private void FitToPillarbox() => Pillarbox.FitToArea(uiDocument.rootVisualElement);

    private void BindRefferences()
    {
        Instance = this;

        if (uiDocument == null)
            uiDocument = GetComponent<UIDocument>();

        var root = uiDocument.rootVisualElement;
        healthFill = root.Q<VisualElement>("HealthFill");
        healthWaiting = root.Q<VisualElement>("HealthWaiting");
        healthToCome = root.Q<VisualElement>("HealthToCome");
        shieldFill = root.Q<VisualElement>("ShieldFill");
        healthText = root.Q<Label>("HealthText");
        shieldText = root.Q<Label>("ShieldText");
        xpFill = root.Q<VisualElement>("XPFill");
        xpText = root.Q<Label>("XPText");
        levelText = root.Q<Label>("LevelText");
        waveText = root.Q<Label>("WaveText");
        pausedText = root.Q<Label>("PausedText");
        upgradePanel = root.Q<VisualElement>("UpgradePanel");
        upgradeHeader = root.Q<Label>("UpgradeHeader");
        root.Q<Button>("PauseButton").clicked += PauseUnpause;
        optionButtons = new[]
        {
            root.Q<Button>("UpgradeOption1"),
            root.Q<Button>("UpgradeOption2"),
            root.Q<Button>("UpgradeOption3"),
            root.Q<Button>("UpgradeOption4")
        };
        rerollButton = root.Q<Button>("RerollButton");
        rerollButton.clicked += Reroll;
        weaponButtonOverlays = new[]
        {
            new UICooldownDurationOverlay(root.Q<Button>("Weapon1")),
            new UICooldownDurationOverlay(root.Q<Button>("Weapon2")),
            new UICooldownDurationOverlay(root.Q<Button>("Weapon3")),
            new UICooldownDurationOverlay(root.Q<Button>("Weapon4"))
        };
        abilityButtonOverlay = new UICooldownDurationOverlay(root.Q<Button>("Ability1"));
        boundWeapons = new WeaponModule[weaponButtonOverlays.Length];

        bottomHud = root.Q<VisualElement>("HudPanel");
        root.RegisterCallback<GeometryChangedEvent>(_ => UpdateFreeArea());
        bottomHud.RegisterCallback<GeometryChangedEvent>(_ => UpdateFreeArea());
    }

    // The root fills the game area, so the HUD's edge as a share of the root is a share of the camera's view.
    private void UpdateFreeArea()
    {
        Rect area = uiDocument.rootVisualElement.worldBound;
        if (area.height <= 0f)
            return;

        // Panel y runs down, viewport y up.
        float hudShare = (area.yMax - bottomHud.worldBound.yMin) / area.height;
        FreeArea = new Rect(0f, hudShare, 1f, 1f - hudShare);
    }
    public void BindWeaponButton(GameObject weapon, int index){
        if (boundWeapons[index] != null)
            boundWeapons[index].OnCooldownChanged -= weaponButtonOverlays[index].SetCooldownFill;
        boundWeapons[index] = weapon.GetComponent<WeaponModule>();
        boundWeapons[index].OnCooldownChanged += weaponButtonOverlays[index].SetCooldownFill;
        weaponButtonOverlays[index].button.style.backgroundImage =
                new StyleBackground(weapon.GetComponent<SpriteRenderer>().sprite.texture);
    }

    // An evolved weapon takes over its predecessor's button.
    private void OnModuleReplaced(ModuleBase old, ModuleBase replacement)
    {
        if (old is not WeaponModule weapon)
            return;

        int index = Array.IndexOf(boundWeapons, weapon);
        if (index >= 0)
            BindWeaponButton(replacement.gameObject, index);
    }

    // Every player ship: the drafted one, and one rebuilt when its core evolves. The old ship's own events go with it;
    // only the button's click handler is the HUD's to remove.
    private void BindPlayer(Player spawned)
    {
        if (player is not null)
            abilityButtonOverlay.button.clicked -= player.Ability.Activate;

        player = spawned;
        player.CoreModule.OnHPShieldsChanged += UpdateBars;
        player.ModuleManager.OnModuleReplaced += OnModuleReplaced;

        abilityButtonOverlay.button.clicked += player.Ability.Activate;
        player.Ability.OnCooldownChanged += abilityButtonOverlay.SetCooldownFill;
        player.Ability.OnDurationChanged += abilityButtonOverlay.SetDurationFill;
        player.Ability.OnIconChanged += abilityButtonOverlay.SetIcon;
        player.Ability.OnActivatableChanged += abilityButtonOverlay.SetClickable;
        abilityButtonOverlay.SetClickable(player.Ability.IsActivatable);
        UpdateBars();
    }
    // Stopgap run end: the game freezes until a tap restarts it. The death animation and run end screen
    // come with the UI pass.
    private void ShowRunOver()
    {
        runOver = true;
        SetUpgradeOverlayVisible(false);
        Time.timeScale = 0f;
        pausedText.text = "Run over\nTap to restart";
        pausedText.visible = true;
    }

    // Runs at time scale 0 too. A press held from before the death doesn't count.
    private void Update()
    {
        // Mouse or touch. Named in full: UIElements has pointer types of its own.
        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (runOver && pointer != null && pointer.press.wasPressedThisFrame)
            GameController.Instance.RestartRun();

        if (player == null)
            return;
        // The shield bar flashes while the shields are offline (Disrupted).
        shieldFill.style.opacity = player.CoreModule.ShieldsOffline ? ShipCoreModule.OfflineShieldFlash : 1f;
        UpdateWaitingDamage();
        UpdateHealthToCome();
    }

    // The hits still waiting to land on the hull (Numbing Rage), as a share of the hull that's left.
    private void UpdateWaitingDamage()
    {
        float waiting = 0f;
        foreach (DelayedDamageEffect hit in player.EffectManager.Running<DelayedDamageEffect>())
            waiting += hit.Damage;
        float hull = player.CoreModule.CurrentHealth;
        healthWaiting.style.width = Length.Percent(hull > 0f ? Mathf.Clamp01(waiting / hull) * 100f : 0f);
    }

    // The hull that hits still give back (Quick Patch) and the repair that's stored (Spare Parts), in percent of the
    // max like the bar.
    private void UpdateHealthToCome()
    {
        float toCome = 0f;
        foreach (RecoverDamageEffect patch in player.EffectManager.Running<RecoverDamageEffect>())
            toCome += patch.HullToCome;
        foreach (StoredRepairEffect store in player.EffectManager.Running<StoredRepairEffect>())
            toCome += store.Stored;
        float hull = player.CoreModule.HealthFraction * 100f;
        healthToCome.style.left = Length.Percent(hull);
        healthToCome.style.width = Length.Percent(Mathf.Min(toCome, 100f - hull));
    }

    private void PauseUnpause()
    {
        if (runOver)
            return;

        Time.timeScale = Time.timeScale == 0f?1f:0f;
        pausedText.visible = Time.timeScale == 0f;
    }

    private void StartDraftSequence(int levelsGained)
    {
        if (levelsGained <= 0)
            return;

        if (player == null)
        {
            
            return;
        }
        
        QueueDraftPicks(levelsGained);
        ShowNextDraftOrResume();
    }

    private void ShowNextDraftOrResume()
    {
        Time.timeScale = 0f;
        if (pendingShipDrafts > 0)
            ShowShipDraft();
        else if (pendingWeaponDrafts > 0)
            ShowModuleDraft(weaponDraftService, currentWeaponOptions, ref pendingWeaponDrafts, "Choose Weapon", def => def.Description);
        else if (pendingShipModuleDrafts > 0)
            ShowModuleDraft(shipModuleDraftService, currentShipModuleOptions, ref pendingShipModuleDrafts, "Choose Ship Module", def => def.Description);
        else if (pendingUpgradeDrafts > 0)
            ShowUpgradeDraft();
        else
        {
            SetUpgradeOverlayVisible(false);
            Time.timeScale = 1f;
            // The count of saved drafts may have changed.
            UpdateLevelText(0);
        }
    }

    // Dev shortcut: an extra ship-module draft, shown at once.
    public void QueueShipModuleDraft()
    {
        pendingShipModuleDrafts++;
        ShowNextDraftOrResume();
    }

    // Dev shortcut: an extra weapon draft, shown at once.
    public void QueueWeaponDraft()
    {
        pendingWeaponDrafts++;
        ShowNextDraftOrResume();
    }

    private void ShowShipDraft()
    {
        upgradePanel?.AddToClassList("ship-draft-active");
        upgradePanel?.RemoveFromClassList("weapon-draft-active");

        currentShipOptions = shipDraftService.GetDraftOptions(3);

        if (currentShipOptions.Count == 0)
        {
            pendingShipDrafts--;
            ShowNextDraftOrResume();
            return;
        }

        PopulateDraftButtons("Choose Your Ship", currentShipOptions.Count,
            i =>
            {
                ShipDefinition def = currentShipOptions[i];
                ClearRarityClasses(optionButtons[i]);
                optionButtons[i].text = $"{def.DisplayName}\n{def.Description}";
            });
    }

    // Weapon and ship-module drafts. With no candidates, the draft becomes an upgrade draft, so no level is lost.
    private void ShowModuleDraft<T>(ModuleDraftService<T> service, List<T> options, ref int pending,
        string title, Func<T, string> describe) where T : ModuleDefinition
    {
        upgradePanel?.AddToClassList("weapon-draft-active");
        upgradePanel?.RemoveFromClassList("ship-draft-active");

        options.Clear();
        options.AddRange(service.GetDraftOptions(player, 3));

        if (options.Count == 0)
        {
            pending--;
            pendingUpgradeDrafts++;
            ShowNextDraftOrResume();
            return;
        }

        string header = pending > 1 ? $"{title} ({pending} picks remaining)" : title;

        PopulateDraftButtons(header, options.Count,
            i =>
            {
                ClearRarityClasses(optionButtons[i]);
                optionButtons[i].text = $"{options[i].DisplayName}\n{describe(options[i])}";
            });
    }

    private void ShowUpgradeDraft()
    {
        upgradePanel?.RemoveFromClassList("weapon-draft-active");
        upgradePanel?.RemoveFromClassList("ship-draft-active");

        UpgradeDraft draft = upgradeDraftService.Draw(player.UpgradeManager);
        currentOptions = draft.Options;

        if (currentOptions.Count == 0)
        {
            pendingUpgradeDrafts = 0;
            ShowNextDraftOrResume();
            return;
        }

        string header = pendingUpgradeDrafts > 1
            ? $"Choose Upgrade ({pendingUpgradeDrafts} picks remaining)"
            : "Choose Upgrade";

        PopulateDraftButtons(header, currentOptions.Count,
            i =>
            {
                UpgradeDraftOption opt = currentOptions[i];
                if (opt.IsEvolution)
                {
                    ClearRarityClasses(optionButtons[i]);
                    // The upgrades that evolve with it go in a tooltip later (user, F2), not on the card.
                    optionButtons[i].text = $"[Evolution] {opt.Path.DisplayName}\n{opt.Module.DisplayName} · evolve\n{opt.Path.Description}";
                    return;
                }

                UpgradeDefinition upgrade = opt.Upgrade;
                ApplyRarityClass(optionButtons[i], upgrade.Rarity);
                optionButtons[i].text = $"[{upgrade.Rarity}] {upgrade.DisplayName}\n{DescribeSlot(upgrade)}\n{upgrade.Description}" +
                                        ModuleBonusLine(upgrade.Investment, InvestmentDefinition.PicksOf(upgrade));
            });

        int rerolls = RerollsLeft(draft);
        rerollButton.text = $"Reroll ({rerolls} left)";
        rerollButton.style.display = rerolls > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // What the draft allows per sector, minus those used in this one.
    private int RerollsLeft(UpgradeDraft draft)
    {
        int sector = EnemySpawnController.Instance.SectorsStarted;
        if (sector != rerollSector)
        {
            rerollSector = sector;
            rerollsUsed = 0;
        }
        return draft.RerollsPerSector - rerollsUsed;
    }

    // Draws the upgrade draft that's shown anew. Records name what was offered as a draft with "Reroll" picked.
    private void Reroll()
    {
        GameController.Instance.Recorder.RecordDraft("Upgrade",
            currentOptions.ConvertAll(option => option.RecordName), "Reroll");
        rerollsUsed++;
        ShowUpgradeDraft();
    }

    // What the pick grows besides its effect, in grey and worded as the module's, so it doesn't read as part of the
    // upgrade (user, F2). A tooltip may replace it in the UI pass.
    private static string ModuleBonusLine(InvestmentDefinition investment, float picks) =>
        investment != null ? $"\n<color=#9A9A9A>{investment.CardLine(picks)}</color>" : "";

    // Where the pick goes, counted after it: "Cannon · new slot 2/3", "Core · stack 3/4", "Minigun · infinite ×5".
    private string DescribeSlot(UpgradeDefinition upgrade)
    {
        UpgradeManager upgrades = player.UpgradeManager;
        ModuleDefinition group = upgrades.GroupOf(upgrade);
        EvolutionPathDefinition path = upgrades.GetPath(group);
        string module = path != null ? path.DisplayName : group.DisplayName;
        int stacks = upgrades.GetStackCount(upgrade) + 1;

        string slot;
        if (upgrade.IsInfinite)
            slot = $"infinite ×{stacks}";
        else if (stacks > 1)
            slot = $"stack {stacks}/{upgrade.MaxStacks}";
        else if (upgrade.Role == UpgradeRole.Evolution)
            slot = "evolution slot";
        else
            slot = $"new slot {upgrades.GetUsedBaseSlots(group) + 1}/{UpgradeManager.BaseSlots}";
        return $"{module} · {slot}";
    }

    private void PopulateDraftButtons(string header, int activeCount, System.Action<int> configureButton)
    {
        SetUpgradeOverlayVisible(true);
        if (upgradeHeader != null)
            upgradeHeader.text = header;
        // Only for upgrade drafts, which show it themselves.
        rerollButton.style.display = DisplayStyle.None;

        for (int i = 0; i < optionButtons.Length; i++)
        {
            Button button = optionButtons[i];
            if (button == null)
                continue;

            if (i < activeCount)
            {
                button.style.display = DisplayStyle.Flex;
                button.SetEnabled(true);
                configureButton(i);
            }
            else
            {
                ClearRarityClasses(button);
                button.style.display = DisplayStyle.None;
                button.SetEnabled(false);
            }
        }
    }

    private void OnUpgradeOptionClicked(int index)
    {
        if (pendingShipDrafts > 0)
        {
            if (index < 0 || index >= currentShipOptions.Count)
                return;

            RecordDraft("Ship", currentShipOptions, index, ship => ship.name);
            // The HUD binds to it through OnPlayerSpawned.
            GameController.Instance.SpawnPlayer(currentShipOptions[index]);
            pendingShipDrafts--;
        }
        else if (pendingWeaponDrafts > 0)
        {
            if (index < 0 || index >= currentWeaponOptions.Count)
                return;

            RecordDraft("Weapon", currentWeaponOptions, index, weapon => weapon.name);
            player.ModuleManager.AddWeapon(currentWeaponOptions[index]);
            pendingWeaponDrafts--;
        }
        else if (pendingShipModuleDrafts > 0)
        {
            if (index < 0 || index >= currentShipModuleOptions.Count)
                return;

            RecordDraft("ShipModule", currentShipModuleOptions, index, module => module.name);
            player.ModuleManager.AddShipModule(currentShipModuleOptions[index]);
            pendingShipModuleDrafts--;
        }
        else
        {
            if (index < 0 || index >= currentOptions.Count)
                return;

            UpgradeDraftOption picked = currentOptions[index];
            RecordDraft("Upgrade", currentOptions, index, option => option.RecordName);
            if (picked.IsEvolution)
                player.UpgradeManager.Evolve(picked.Module, picked.Path);
            else
                player.UpgradeManager.AddUpgrade(picked.Upgrade);
            pendingUpgradeDrafts--;
        }

        ShowNextDraftOrResume();
    }

    private static void RecordDraft<T>(string kind, List<T> options, int picked, Func<T, string> recordName)
    {
        GameController.Instance.Recorder.RecordDraft(kind, options.ConvertAll(option => recordName(option)),
            recordName(options[picked]));
    }

    private void QueueDraftPicks(int levelsGained)
    {
        int currentLevel = GameController.Instance.CurrentLevel;
        int firstGainedLevel = currentLevel - levelsGained + 1;

        for (int level = firstGainedLevel; level <= currentLevel; level++)
        {
            if (GameController.Instance.IsWeaponDraftLevel(level))
                pendingWeaponDrafts++;
            else if (GameController.Instance.IsShipModuleDraftLevel(level))
                pendingShipModuleDrafts++;
            else
                QueueUpgradeDraft();
        }
    }

    // Null unless something makes upgrade drafts wait (Payday).
    private SaveDraftsEffect DraftSaver =>
        player != null ? player.EffectManager.Running<SaveDraftsEffect>().FirstOrDefault() : null;

    private void QueueUpgradeDraft()
    {
        SaveDraftsEffect saver = DraftSaver;
        if (saver == null)
        {
            pendingUpgradeDrafts++;
            return;
        }

        savedUpgradeDrafts++;
        if (savedUpgradeDrafts < saver.WaitFor)
            return;
        savedUpgradeDrafts = 0;
        pendingUpgradeDrafts += saver.ThenGive;
    }

    // -------------------------------------------------------------------------
    // Bar updates
    // -------------------------------------------------------------------------

    private void UpdateBars()
    {
        UpdateHealthBar();
        UpdateShieldBar();
    }

    private void UpdateHealthBar()
    {

        float currentHealth = player.CoreModule.CurrentHealth;
        float maxHealth = player.CoreModule.CurrentMaxHealth;

        float fillPercent = maxHealth > 0 ? currentHealth / maxHealth : 0;
        healthFill.style.width = Length.Percent(Mathf.Clamp01(fillPercent) * 100f);
        healthText.text = $"{currentHealth:F0}/{maxHealth}";
    }

    private void UpdateShieldBar()
    {
        float currentShields = player.CoreModule.CurrentShields;
        // Shields turned into hull show as none, like a ship's without any.
        bool scrapped = player.EffectManager.Running<ShieldsToHullEffect>().Any();
        float maxShields = scrapped ? 0f : player.CoreModule.CurrentMaxShields;

        float fillPercent = maxShields > 0 ? currentShields / maxShields : 0;
        shieldFill.style.width = Length.Percent(Mathf.Clamp01(fillPercent) * 100f);
        shieldText.text = $"{currentShields:F0}/{maxShields}";
        // Purple shields override the stylesheet colour; Null falls back to it.
        shieldFill.style.backgroundColor = player.CoreModule.HasHardenedShields
            ? new StyleColor(ShipCoreModule.HardenedShieldColor) : new StyleColor(StyleKeyword.Null);
    }

    private void UpdateXPBar()
    {
        float currentXP = GameController.Instance.CurrentXP;
        float xpRequired = GameController.Instance.XPRequiredForNextLevel;

        float fillPercent = xpRequired > 0 ? currentXP / xpRequired : 0;
        xpFill.style.width = Length.Percent(Mathf.Clamp01(fillPercent) * 100f);
        xpText.text = $"{currentXP:F0}/{xpRequired:F0}";
    }

    private void UpdateLevelText(int levelsIncrease)
    {
        SaveDraftsEffect saver = DraftSaver;
        string saved = saver != null ? $" · drafts {savedUpgradeDrafts}/{saver.WaitFor}" : "";
        levelText.text = $"Level {GameController.Instance.CurrentLevel}{saved}";
    }
    private void UpdateWaveText(WaveDefinition wave,int waveNumber)
    {
        waveText.text = $"Wave {waveNumber}: {EnemySpawnController.Instance.CurrentSectorName} - {wave.WaveName}";
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    // The mouse or the touch: Pointer covers both.
    public bool IsCursorOverUI()
    {
        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null)
            return false;

        var root = uiDocument.rootVisualElement;
        var screenPos = pointer.position.ReadValue();
        screenPos.y = Screen.height - screenPos.y; // flip bottom-up -> top-down
        var panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, screenPos);
        var picked = root.panel.Pick(panelPos);
        var hudPanel = root.Q<VisualElement>("HudPanel");
        
        if (picked == null || !picked.visible) return false;
        
        if (!upgradePanel.visible && upgradePanel.Contains(picked))
            return false;
        return true;
    }

    private void SetUpgradeOverlayVisible(bool visible)
    {
        if (upgradePanel == null)
            return;
        upgradePanel.visible = visible;
        pausedText.visible = false;
    }

    private void ApplyRarityClass(Button button, UpgradeRarity rarity)
    {
        ClearRarityClasses(button);

        switch (rarity)
        {
            case UpgradeRarity.Rare:
                button.AddToClassList(RarityClassRare);
                break;
            case UpgradeRarity.Epic:
                button.AddToClassList(RarityClassEpic);
                break;
            case UpgradeRarity.Legendary:
                button.AddToClassList(RarityClassLegendary);
                break;
            default:
                button.AddToClassList(RarityClassCommon);
                break;
        }
    }

    private void ClearRarityClasses(Button button)
    {
        button.RemoveFromClassList(RarityClassCommon);
        button.RemoveFromClassList(RarityClassRare);
        button.RemoveFromClassList(RarityClassEpic);
        button.RemoveFromClassList(RarityClassLegendary);
    }
}