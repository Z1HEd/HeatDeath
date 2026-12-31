using System.Collections.Generic;
using UnityEngine;

// A look shown on a ship while a VisualEffect with this prefab is on it: a stun's sparks, a slow's streaks.
// ShipAppearance keeps one instance per prefab as a child of the ship and calls End once no effect shows it. It draws
// its material on sprites placed where the look belongs, fades in, and after End fades out and removes itself. Its
// shader gets the fade as the sprite's alpha, the seconds until the look ends as _TimeLeft, and the shares of the ship's
// hull and shields left as _HullShare and _ShieldShare. A shader that draws the hull again (StatusCut) also gets how the
// covered sprite looks now: its colour, tints and a ghost's see-through hull included, as _SpriteColor, and the damage
// flash as _Flash. Other components on the prefab (ThrusterCut, HullTint, ThrusterColor) act while it's there.
public class StatusVisual : MonoBehaviour
{
    public enum Placement { Hull = 0, Weapons = 1, HullAndWeapons = 2 }

    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int TimeLeftId = Shader.PropertyToID("_TimeLeft");
    private static readonly int HullShareId = Shader.PropertyToID("_HullShare");
    private static readonly int ShieldShareId = Shader.PropertyToID("_ShieldShare");
    private static readonly int SpriteColorId = Shader.PropertyToID("_SpriteColor");
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    // What a look without an end gets as its time left.
    private const float Endless = 1000f;

    [Tooltip("Empty for a look drawn only by other components on the prefab (ShockSparks).")]
    [SerializeField] private Material material;
    [Tooltip("Hull: a copy of the ship's sprite. Weapons: a copy of each weapon's sprite, including weapons added " +
             "later. Hull And Weapons: both, as one look (Bulwark's steel skin).")]
    [SerializeField] private Placement placement = Placement.Hull;
    [Tooltip("Hull: the copy's size relative to the ship's sprite (the shield is drawn at 1.12).")]
    [SerializeField] private float hullScale = 1f;
    [SerializeField] private float fadeTime = 0.15f;
    [Tooltip("Particles on the prefab stop appearing this many seconds before the look ends, so the last ones finish " +
             "with it (Ambush's smoke). They come back if the look is lengthened. 0: they stop as it ends.")]
    [SerializeField, Min(0f)] private float particlesEndEarly;
    [Tooltip("Sorting order above the sprite it covers.")]
    [SerializeField] private int sortingOffset = 5;

    private Ship ship;
    // The sprites it draws, each with the sprite it covers.
    private readonly List<(SpriteRenderer part, SpriteRenderer covered)> parts = new();
    private readonly HashSet<WeaponModule> coveredWeapons = new HashSet<WeaponModule>();
    private MaterialPropertyBlock block;
    // A random number for the look's shader (_Seed), so two ships with one look don't look alike (Burning's patches).
    private float seed;
    private float shown;
    private bool ending;
    // Seconds until it ends; below 0 while it fades out, so an animation that follows it never stops (the rage's beat).
    private float timeLeft = Endless;
    // Whether the prefab's particles appear now.
    private bool emitting = true;

    // How far it has faded in, from 0 (hidden) to 1.
    public float Shown => shown;
    // The effect that shows it, the longest one if several do. Set by ShipAppearance.
    public Effect ShownBy { private get; set; }
    // How many effects show it now, for a look with a part for each (PlatesVisual); 0 once it's ending. Set by
    // ShipAppearance.
    public int Times { get; set; }

    // Particles on the prefab stop appearing, and those already there have Fade Time left to finish.
    public void End()
    {
        ending = true;
        Times = 0;
        EmitParticles(false);
    }

    private void EmitParticles(bool emit)
    {
        if (emit == emitting)
            return;
        emitting = emit;
        foreach (var particles in GetComponentsInChildren<ParticleSystem>())
            if (emit)
                particles.Play();
            else
                particles.Stop();
    }

    private void Start()
    {
        ship = GetComponentInParent<Ship>();
        if (ship == null)
        {
            Debug.LogError($"{name}: a StatusVisual needs a ship to sit on");
            Destroy(gameObject);
            return;
        }

        block = new MaterialPropertyBlock();
        seed = Random.Range(0f, 100f);
        if (material != null && placement != Placement.Weapons)
        {
            Cover(ship.GetComponent<SpriteRenderer>(), transform);
            transform.localScale = Vector3.one * hullScale;
        }
    }

    private void Update()
    {
        shown = Mathf.MoveTowards(shown, ending ? 0f : 1f, Time.deltaTime / Mathf.Max(fadeTime, 1e-3f));
        if (ending && shown <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        if (placement != Placement.Hull && material != null)
            CoverNewWeapons();
        timeLeft = ending || ShownBy == null ? timeLeft - Time.deltaTime : Mathf.Min(ShownBy.TimeLeft, Endless);
        if (!ending)
            EmitParticles(timeLeft > particlesEndEarly);

        ShipCoreModule core = ship.CoreModule;
        // A ship without shields isn't missing any.
        float shieldShare = core.MaxShields > 0f ? core.ShieldFraction : 1f;
        foreach (var (part, covered) in parts)
        {
            if (part == null)
                continue;
            part.color = new Color(1f, 1f, 1f, shown);
            part.GetPropertyBlock(block);
            block.SetFloat(TimeLeftId, timeLeft);
            block.SetFloat(HullShareId, core.HealthFraction);
            block.SetFloat(ShieldShareId, shieldShare);
            block.SetColor(SpriteColorId, covered.color);
            block.SetColor(FlashId, ship.Flash);
            part.SetPropertyBlock(block);
        }
    }

    private void CoverNewWeapons()
    {
        foreach (var module in ship.ModuleManager.Modules)
            if (module is WeaponModule weapon && weapon != null && coveredWeapons.Add(weapon))
                Cover(weapon.GetComponent<SpriteRenderer>(), weapon.transform);
    }

    // A copy of the sprite on the object that shows it, so it follows it.
    private void Cover(SpriteRenderer source, Transform parent)
    {
        if (source != null)
            MakePart(source, parent).sprite = source.sprite;
    }

    private SpriteRenderer MakePart(SpriteRenderer source, Transform parent)
    {
        var part = new GameObject(name).AddComponent<SpriteRenderer>();
        part.transform.SetParent(parent, false);
        part.sharedMaterial = material;
        part.sortingLayerID = source.sortingLayerID;
        part.sortingOrder = source.sortingOrder + sortingOffset;
        part.color = new Color(1f, 1f, 1f, 0f);
        part.GetPropertyBlock(block);
        block.SetFloat(SeedId, seed);
        part.SetPropertyBlock(block);
        parts.Add((part, source));
        return part;
    }

    // Weapon copies sit on the weapons, not under this object.
    private void OnDestroy()
    {
        foreach (var (part, _) in parts)
            if (part != null && part.transform.parent != transform)
                Destroy(part.gameObject);
    }
}
