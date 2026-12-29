using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// A test bench for looks and weapons. It spawns ships in a grid and gives each the effects listed here, usually a
// VisualEffect with the look being tested; a tap or click switches them off and on, to see the look fade out and in.
// With a player ship, it also spawns that ship carrying the listed weapons and following the pointer as in a run, so
// shots can be seen hitting, and the same tap switches its upgrades off and on, to compare, or sets off what happens at
// the end of its ability (Tap Ends Ability). The ships hold still (their pilots and weapons are off), and one destroyed
// comes back after a moment. Every new look or shader gets a scene with one in Assets/Scenes/LookTests (CLAUDE.md).
public class LookTestBench : MonoBehaviour
{
    [Tooltip("Ship prefabs to show, in rows of Columns, left to right and top to bottom.")]
    [SerializeField] private List<GameObject> ships = new();
    [SerializeField, Min(1)] private int columns = 2;
    [Tooltip("Distance between neighbouring ships' centres, in world units.")]
    [SerializeField] private Vector2 spacing = new Vector2(3f, 4f);
    [Tooltip("What every ship gets while they're on. Without a duration they last until switched off.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    [Tooltip("Seconds before a destroyed ship comes back.")]
    [SerializeField] private float respawnDelay = 1.5f;

    [Header("Weapons")]
    [Tooltip("A player ship carrying Weapons; empty for none.")]
    [SerializeField] private GameObject player;
    [SerializeField] private Vector2 playerPosition = new Vector2(0f, -6f);
    [Tooltip("Weapon prefabs put on the player ship's turret mounts, in order.")]
    [SerializeField] private List<GameObject> weapons = new();
    [Tooltip("Upgrades the player ship has while they're on, at their max stacks.")]
    [SerializeField] private List<UpgradeDefinition> upgrades = new();
    [Tooltip("A tap starts the player ship's ability and ends it at once, for looks at its end (Payback's blast), " +
             "instead of switching the effects and upgrades.")]
    [SerializeField] private bool tapEndsAbility;

    private EffectManager playerShip;
    private EffectManager[] spawned;
    // When each ship was found destroyed, or -1 while it's there.
    private float[] goneSince;
    private bool effectsOn = true;

    private void Start()
    {
        spawned = new EffectManager[ships.Count];
        goneSince = new float[ships.Count];
        for (int i = 0; i < ships.Count; i++)
            Spawn(i);

        if (player == null)
            return;
        playerShip = Instantiate(player, playerPosition, Quaternion.identity).GetComponent<EffectManager>();
        SetUpgrades();
        Transform mounts = playerShip.transform.Find("TurretMounts");
        for (int i = 0; i < weapons.Count && mounts != null && i < mounts.childCount; i++)
            Instantiate(weapons[i], mounts.GetChild(i));
    }

    private void Update()
    {
        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame)
        {
            if (tapEndsAbility)
                EndAbility();
            else
                SwitchEffects();
        }

        for (int i = 0; i < spawned.Length; i++)
        {
            if (spawned[i] != null)
                continue;
            if (goneSince[i] < 0f)
                goneSince[i] = Time.time;
            else if (Time.time - goneSince[i] >= respawnDelay)
                Spawn(i);
        }
    }

    private void SwitchEffects()
    {
        effectsOn = !effectsOn;
        foreach (EffectManager ship in spawned)
            if (ship != null)
                SetEffects(ship);
        if (playerShip != null)
            SetUpgrades();
    }

    private void EndAbility()
    {
        if (playerShip == null)
            return;
        AbilityModule ability = playerShip.GetComponent<AbilityModule>();
        ability.ForceActivate();
        ability.Deactivate();
    }

    private void Spawn(int index)
    {
        int rows = Mathf.CeilToInt(ships.Count / (float)columns);
        int row = index / columns, column = index % columns;
        var offset = new Vector2((column - (columns - 1) / 2f) * spacing.x, ((rows - 1) / 2f - row) * spacing.y);
        GameObject ship = Instantiate(ships[index], (Vector2)transform.position + offset, Quaternion.identity);

        // Held still: a pilot would chase the player ship, and weapons would fire at it. A module joins its ship in its
        // Start, which a switched-off weapon never runs, so the ship takes its modules now: looks on the weapons find
        // them there (user, 2026-12-21: the guns didn't burn).
        foreach (var pilot in ship.GetComponentsInChildren<ControlBehaviour>())
            pilot.enabled = false;
        foreach (var crowd in ship.GetComponentsInChildren<CrowdBehaviour>())
            crowd.enabled = false;
        ship.GetComponent<ModuleManager>().RegisterModules();
        foreach (var weapon in ship.GetComponentsInChildren<WeaponModule>())
            weapon.enabled = false;

        spawned[index] = ship.GetComponent<EffectManager>();
        goneSince[index] = -1f;
        SetEffects(spawned[index]);
    }

    private void SetEffects(EffectManager ship)
    {
        if (effectsOn)
            ship.SetEffects(this, effects.ConvertAll(effect => effect.Copy()));
        else
            ship.ClearEffects(this);
    }

    private void SetUpgrades()
    {
        foreach (UpgradeDefinition upgrade in upgrades)
            if (effectsOn)
                playerShip.SetEffects(upgrade,
                    upgrade.Effects.Select(effect => effect.Copy(upgrade.MaxStacks)).ToList());
            else
                playerShip.ClearEffects(upgrade);
    }
}
