using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

// A test bench for looks and weapons. It spawns ships in a grid and gives each the effects listed here, usually a
// VisualEffect with the look being tested; a tap or click switches them off and on, to see the look fade out and in.
// With a player ship, it also spawns that ship carrying the listed weapons and ship modules and following the pointer as
// in a run, so shots can be seen hitting, and the same tap switches its upgrades off and on, to compare, or sets off
// what happens at the end of its ability (Tap Ends Ability), a blast at the ship (Tap Effects), or a hit on it (Tap
// Damage).
// The ships hold still (their pilots and weapons are off), a pushed one flies back to its place, and one destroyed comes
// back after a moment.
// Every new look or shader gets a scene with one in Assets/Scenes/LookTests (CLAUDE.md).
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
    [Tooltip("Ship modules the player ship has. They work as in a run, so kills start the rage.")]
    [SerializeField] private List<ShipModuleDefinition> shipModules = new();
    [Tooltip("The paths those ship modules have evolved along.")]
    [SerializeField] private List<EvolutionPathDefinition> evolutionPaths = new();
    [Tooltip("Upgrades the player ship has while they're on, at their max stacks.")]
    [SerializeField] private List<UpgradeDefinition> upgrades = new();
    [Tooltip("A tap starts the player ship's ability and ends it at once, for looks at its end (Payback's blast), " +
             "instead of switching the effects and upgrades.")]
    [SerializeField] private bool tapEndsAbility;
    [Tooltip("Damage the player ship takes in between, for an ability that blocks it and gives it back (Payback).")]
    [SerializeField, Min(0f)] private float damageDuringAbility;
    [Tooltip("What the player ship is handed at each tap, as from its core: a blast to look at (Blowback). A tap then " +
             "switches nothing.")]
    [SerializeReference, SubclassSelector] private List<Effect> tapEffects = new();
    [Tooltip("Each tap hits the player ship from a random side for this much, but never destroys it: for looks that " +
             "follow its hull and shields, or a blocked hit's, with a trigger that blocks hits among Tap Effects. A " +
             "tap then switches nothing. 0 for no hit.")]
    [SerializeField, Min(0f)] private float tapDamage;

    // How fast a pushed ship flies back, in units per second.
    private const float ReturnSpeed = 2f;

    private EffectManager playerShip;
    private ModuleManager playerModules;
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
        Transform mounts = playerShip.transform.Find("TurretMounts");
        for (int i = 0; i < weapons.Count && mounts != null && i < mounts.childCount; i++)
            Instantiate(weapons[i], mounts.GetChild(i));
        // Its modules now rather than in their Start: the upgrades below come through them.
        playerModules = playerShip.GetComponent<ModuleManager>();
        playerModules.RegisterModules();
        foreach (ShipModuleDefinition shipModule in shipModules)
        {
            ModuleDefinition definition = playerModules.AddShipModule(shipModule).ModuleDefinition;
            foreach (EvolutionPathDefinition path in evolutionPaths)
                if (definition.EvolutionPaths.Contains(path))
                    playerModules.ReplaceModule(definition, path.EvolvedPrefab);
        }
        SetUpgrades();
    }

    private void Update()
    {
        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame)
        {
            if (tapEndsAbility)
                EndAbility();
            else if (tapEffects.Count > 0 || tapDamage > 0f)
                TapPlayer();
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

    // A ship that was pushed goes back once the push has faded, so the next blast finds it in the same place.
    private void FixedUpdate()
    {
        for (int i = 0; i < spawned.Length; i++)
        {
            if (spawned[i] == null || spawned[i].GetComponent<Ship>().KnockbackVelocity.magnitude > 0.2f)
                continue;
            var body = spawned[i].GetComponent<Rigidbody2D>();
            if (body.position != PlaceOf(i))
                body.position = Vector2.MoveTowards(body.position, PlaceOf(i), ReturnSpeed * Time.fixedDeltaTime);
        }
    }

    // What's on now and what a tap does: a click just to focus the game switches things off too, which looks like a bug
    // when nothing says so (user, 2026-12-30: "rage test scene shows only the base rage effect").
    private void OnGUI()
    {
        string names = string.Join(", ", upgrades.Select(upgrade => upgrade.DisplayName));
        string what = names != "" ? names : "The look";
        GUI.Label(new Rect(10f, 10f, Screen.width - 20f, 80f),
            tapEndsAbility ? "Tap: use the ability and end it at once"
                : tapEffects.Count > 0 ? "Tap: set it off"
                : tapDamage > 0f ? $"Tap: {tapDamage} damage to your ship"
                : effectsOn ? $"ON: {what}. Tap to switch off." : $"OFF: {what}. Tap to switch on.",
            new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true });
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
        if (damageDuringAbility > 0f)
        {
            // Its invincibility holds from the recalculation on.
            playerShip.RecalculateNow();
            playerShip.GetComponent<Ship>().TakeHit(
                Attack.TrueDamage(damageDuringAbility, null, null, playerShip.transform.position));
        }
        ability.Deactivate();
    }

    private void TapPlayer()
    {
        if (playerShip == null)
            return;
        var ship = playerShip.GetComponent<Ship>();
        playerShip.SetEffects(tapEffects, ship.CoreModule.EmitEffects(tapEffects));
        // What the effects change holds from the recalculation on.
        playerShip.RecalculateNow();
        float damage = Mathf.Min(tapDamage, ship.CoreModule.CurrentHealth + ship.CoreModule.ActiveShields - 1f);
        if (damage > 0f)
            ship.TakeHit(Attack.TrueDamage(damage, null, null,
                (Vector2)ship.transform.position + Random.insideUnitCircle.normalized));
    }

    private Vector2 PlaceOf(int index)
    {
        int rows = Mathf.CeilToInt(ships.Count / (float)columns);
        int row = index / columns, column = index % columns;
        var offset = new Vector2((column - (columns - 1) / 2f) * spacing.x, ((rows - 1) / 2f - row) * spacing.y);
        return (Vector2)transform.position + offset;
    }

    private void Spawn(int index)
    {
        GameObject ship = Instantiate(ships[index], PlaceOf(index), Quaternion.identity);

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
        {
            if (!effectsOn)
            {
                playerShip.ClearEffects(upgrade);
                continue;
            }
            // Handed out through its module, as UpgradeManager does: a trigger has its numbers from there.
            ModuleBase giver = playerModules.FindInstance(upgrade.BoundModule);
            List<Effect> copies = upgrade.Effects.Select(effect => effect.Copy(upgrade.MaxStacks)).ToList();
            if (giver != null)
                copies.ForEach(copy => copy.OnEmittedBy(giver));
            playerShip.SetEffects(upgrade, copies);
        }
    }
}
