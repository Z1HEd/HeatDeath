using UnityEngine;
using System.Collections.Generic;

// An ability that releases a blast around the ship (Thunder's EMP).
public class ExplosionAbility : AbilityModule
{
    [SerializeField] private ExplosionStats explosion = new ExplosionStats();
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

        explosion.Release(this, transform.position, EmitHitEffects(baseEffects, effectMultiplier));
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

        explosion.CollectStats(stats);
        stats.Add(cooldown);
        stats.Add(effectMultiplier);
    }
}
