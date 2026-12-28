using UnityEngine;
using System.Collections.Generic;

// An ability that releases a blast around the ship (Thunder's EMP).
public class ExplosionAbility : AbilityModule
{
    [SerializeField] private Explosion blastPrefab;
    [Tooltip("The blast's diameter.")]
    [SerializeField] private ScalarStat diameter = new ScalarStat(StatType.BlastDiameter, 1f, 0.01f);
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's blasts.")]
    [SerializeField] private int detectLayer = 9;
    [SerializeField]
    protected ResourceStat cooldown = new ResourceStat(StatType.Cooldown,1f,0f);
    [SerializeField]
    protected ScalarStat effectMultiplier = new ScalarStat(StatType.EffectMultiplier,1f,0.01f);
    [Tooltip("Applied to the ships the blast hits.")]
    [SerializeReference]
    [SubclassSelector]
    protected List<Effect> baseEffects = new();
    public override bool IsActivatable => cooldown.CurrentValue == 0f;
    public override float CooldownLeft => cooldown.Fraction;

    private void Update()
    {
        if (cooldown.Tick(Time.deltaTime)) RaiseActivatableChanged();
        RaiseCooldownChanged();
    }

    public override void Activate()
    {
        if (!IsActivatable) return;
        cooldown.ResetToMax();
        RaiseActivatableChanged();

        var attack = new Attack(hitterStats.Resolved(), EmitHitEffects(baseEffects, effectMultiplier),
            ModuleDefinition, ship, null, transform.position, 1f);
        Instantiate(blastPrefab, transform.position, transform.rotation).Initialize(attack, diameter, detectLayer);
        RaiseActivated();
    }

    public override void SetCooldownLeft(float share)
    {
        cooldown.SetFraction(share);
        RaiseCooldownChanged();
        RaiseActivatableChanged();
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(diameter);
        hitterStats.CollectStats(stats);
        stats.Add(cooldown);
        stats.Add(effectMultiplier);
    }
}
