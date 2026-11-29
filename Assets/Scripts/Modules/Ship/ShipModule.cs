using System.Collections.Generic;
using UnityEngine;

// A drafted module with one role, such as defense, mobility, or economy. It isn't a weapon, though a
// feature may deal incidental damage (reflection, a burst on hit). Its features decide what it does;
// it forwards its lifecycle and stats to them. Its effects have the strength they're set to: upgrades on
// its tag change its features' stats (duration, cooldown) or add effects to its buff, never scale it as a whole.
public class ShipModule : ModuleBase
{
    [Tooltip("What the module does.")]
    [SerializeReference, SubclassSelector] private List<ShipModuleFeature> features = new();

    // Copies with durations scaled by the module's Duration modifier.
    public List<Effect> Emit(IReadOnlyList<Effect> templates) => EmitEffects(templates);

    // The same for a triggered buff or its after phase, with the effects upgrades add to that part.
    public List<Effect> EmitBuff(IReadOnlyList<Effect> templates, BuffPart part = BuffPart.During) =>
        EmitBuffEffects(templates, 1f, part);

    // On-hit effects for something the module hits with (a blast), with those upgrades grant it.
    public HitEffects EmitHits(IReadOnlyList<Effect> templates) => EmitHitEffects(templates);

    protected override void Start()
    {
        base.Start();
        foreach (var feature in features)
            feature?.OnStart(this);
    }

    private void Update()
    {
        foreach (var feature in features)
            feature?.Tick(this, Time.deltaTime);
    }

    protected override void OnDestroy()
    {
        foreach (var feature in features)
            feature?.OnDestroy(this);
        base.OnDestroy();
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        foreach (var feature in features)
            feature?.CollectStats(stats);
    }
}
