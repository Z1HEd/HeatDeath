using System.Collections.Generic;
using UnityEngine;

// What effects do to a ship's look and layer. EffectManager rebuilds it from every active effect on
// each recalculation, like stats, so overlapping effects combine and none leaves a stale state behind.
// Looks (VisualEffect) show one instance per prefab. Tints multiply together. The ship is on the Ghost layer while
// any effect makes it a ghost. Thruster styles (colours, smoke) can't combine, so the newest look with one wins.
public class ShipAppearance
{
    private readonly Ship ship;
    private readonly int baseLayer;
    private readonly int ghostLayer = LayerMask.NameToLayer("Ghost");
    // Each renderer's colour before any tint, recorded the first time it's rebuilt.
    private readonly Dictionary<SpriteRenderer, Color> baseColors = new Dictionary<SpriteRenderer, Color>();

    private bool isGhost;
    // The prefabs the active effects show, each with the effect that shows it longest and how many show it, and the
    // looks on the ship: each prefab and its instance. Both oldest first.
    private readonly List<(StatusVisual prefab, Effect shownBy, int times)> wantedVisuals =
        new List<(StatusVisual prefab, Effect shownBy, int times)>();
    private readonly List<(StatusVisual prefab, StatusVisual instance)> shownVisuals =
        new List<(StatusVisual prefab, StatusVisual instance)>();
    // The looks' tints, from when each look appears until it has faded out.
    private readonly List<HullTint> tints = new List<HullTint>();

    // The look whose thruster style wins and the one showing, each by its prefab, so a new instance of the same look
    // (one coming back while it fades out) changes nothing.
    private StatusVisual thrusterSource, shownThrusterSource;
    private ThrusterStyle thrusterStyle;
    private List<ParticleSystem> thrusterOriginals;
    private readonly List<ParticleSystem> thrusterClones = new List<ParticleSystem>();
    // The originals and the clones emitting now.
    private readonly List<ParticleSystem> thrusters = new List<ParticleSystem>();

    public ShipAppearance(Ship ship)
    {
        this.ship = ship;
        baseLayer = ship.gameObject.layer;
    }

    // The thruster particles that can emit: the originals, and the styled copies while a style is set. Looks that act
    // on the engine fire (ThrusterCut) work on these.
    public IReadOnlyList<ParticleSystem> Thrusters
    {
        get
        {
            CollectThrusterOriginals();
            return thrusters;
        }
    }

    public void MakeGhost() => isGhost = true;

    public void Show(StatusVisual prefab, Effect shownBy)
    {
        if (prefab == null)
            return;
        int index = wantedVisuals.FindIndex(wanted => wanted.prefab == prefab);
        if (index < 0)
        {
            wantedVisuals.Add((prefab, shownBy, 1));
            return;
        }
        (_, Effect longest, int times) = wantedVisuals[index];
        wantedVisuals[index] = (prefab, shownBy.TimeLeft > longest.TimeLeft ? shownBy : longest, times + 1);
    }

    public void AddTint(HullTint look)
    {
        tints.Add(look);
        ApplyTints();
    }

    public void RemoveTint(HullTint look)
    {
        tints.Remove(look);
        ApplyTints();
    }

    // Every tint multiplied, the looks' at their fades, on the hull and the weapons.
    public void ApplyTints()
    {
        if (ship == null)
            return;
        Color total = Color.white;
        foreach (var look in tints)
            total *= look.Current;
        Tint(ship.GetComponent<SpriteRenderer>(), total);
        foreach (var weapon in ship.ModuleManager.WeaponModules)
            if (weapon != null)
                Tint(weapon.GetComponent<SpriteRenderer>(), total);
    }

    public void Rebuild(IEnumerable<Effect> effects)
    {
        isGhost = false;
        wantedVisuals.Clear();
        foreach (var effect in effects)
            effect.ApplyToAppearance(this);
        ShowVisuals();
        // The newest look with a style wins. Read from the wanted looks only, so the style changes the moment its
        // effect ends, while the look still fades out.
        thrusterSource = null;
        thrusterStyle = null;
        foreach (var (prefab, instance) in shownVisuals)
            if (instance != null && instance.TryGetComponent(out ThrusterStyle style))
                (thrusterSource, thrusterStyle) = (prefab, style);

        ship.gameObject.layer = isGhost ? ghostLayer : baseLayer;
        ApplyTints();

        if (thrusterSource != shownThrusterSource)
            ShowThrusterStyle();
    }

    // Styles by emitting from fresh clones of the original thrusters. The old clones stop emitting, and their
    // particles fade out as they were; with no style left, the originals emit again.
    private void ShowThrusterStyle()
    {
        shownThrusterSource = thrusterSource;

        foreach (var clone in thrusterClones)
        {
            if (clone == null)
                continue;
            clone.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(clone.gameObject, clone.main.startLifetime.constantMax + clone.main.duration + 0.5f);
        }
        thrusterClones.Clear();
        CollectThrusterOriginals();

        foreach (var original in thrusterOriginals)
        {
            if (thrusterSource == null)
            {
                original.Play();
                continue;
            }

            var clone = Object.Instantiate(original, original.transform.parent);
            clone.transform.SetLocalPositionAndRotation(original.transform.localPosition, original.transform.localRotation);
            clone.transform.localScale = original.transform.localScale;
            thrusterStyle.Apply(clone);

            original.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            clone.Clear();
            clone.Play();
            thrusterClones.Add(clone);
        }

        thrusters.Clear();
        thrusters.AddRange(thrusterOriginals);
        thrusters.AddRange(thrusterClones);
    }

    // Collected before the first clone exists, so clones are never cloned.
    private void CollectThrusterOriginals()
    {
        if (thrusterOriginals != null)
            return;

        thrusterOriginals = new List<ParticleSystem>();
        foreach (var movementModule in ship.ModuleManager.MovementModules)
            thrusterOriginals.AddRange(movementModule.GetComponentsInChildren<ParticleSystem>());
        thrusters.AddRange(thrusterOriginals);
    }

    // A look no effect shows any more fades out and removes itself; a new one is added and fades in.
    private void ShowVisuals()
    {
        for (int i = shownVisuals.Count - 1; i >= 0; i--)
        {
            if (wantedVisuals.Exists(wanted => wanted.prefab == shownVisuals[i].prefab))
                continue;
            if (shownVisuals[i].instance != null)
                shownVisuals[i].instance.End();
            shownVisuals.RemoveAt(i);
        }

        foreach (var (prefab, shownBy, times) in wantedVisuals)
        {
            if (!shownVisuals.Exists(shown => shown.prefab == prefab))
                shownVisuals.Add((prefab, Object.Instantiate(prefab, ship.transform)));
            StatusVisual instance = shownVisuals.Find(shown => shown.prefab == prefab).instance;
            if (instance == null)
                continue;
            instance.ShownBy = shownBy;
            instance.Times = times;
        }
    }

    private void Tint(SpriteRenderer spriteRenderer, Color color)
    {
        if (spriteRenderer == null)
            return;

        if (!baseColors.TryGetValue(spriteRenderer, out Color baseColor))
            baseColors[spriteRenderer] = baseColor = spriteRenderer.color;
        spriteRenderer.color = baseColor * color;
    }
}
