using UnityEngine;
using System.Collections.Generic;
using System;
public class TimedEffectAbility : AbilityModule
{
    [SerializeField]
    protected ResourceStat cooldown = new ResourceStat(StatType.Cooldown,1f,0f);
    [SerializeField]
    protected ResourceStat duration = new ResourceStat(StatType.Duration,1f,0f);
    [SerializeField]
    protected ScalarStat effectMultiplier = new ScalarStat(StatType.EffectMultiplier,1f,0.01f);
    [SerializeReference]
    [SubclassSelector]
    protected List<Effect> baseEffects = new();
    [Tooltip("Given when the ability ends, as a buff after it (Reaper's, after Ghost). It lasts as long as these " +
             "effects do, so give each a duration.")]
    [SerializeReference, SubclassSelector] private List<Effect> afterEffects = new();
    // The after-buff's owner in EffectManager, apart from the ability's own, so ending the ability doesn't clear it.
    private readonly object afterBuff = new object();
    private bool isActive = false;
    public override bool IsActivatable => !isActive && cooldown.CurrentValue == 0f;
    public override bool IsActive => isActive;
    public override float CooldownLeft => cooldown.Fraction;
    public override float DurationLeft => duration.Fraction;
    private void Update()
    {
        if (isActive)
        {
            duration.Consume(Time.deltaTime);
            if (duration <=0) Deactivate();
            RaiseDurationChanged();
        }
        else{
            if (cooldown.Tick(Time.deltaTime)) RaiseActivatableChanged();
            RaiseCooldownChanged();
        }
    }

    public override void Activate()
    {
        if (!IsActivatable) return;
        isActive = true;
        duration.ResetToMax();
        ship.EffectManager.SetEffects(this, EmitBuffEffects(baseEffects, effectMultiplier));
        RaiseActivatableChanged();
        RaiseActivated();
    }

    public override void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        cooldown.ResetToMax();
        RaiseActivatableChanged();
        ship.EffectManager.ClearEffects(this);

        List<Effect> after = EmitBuffEffects(afterEffects, effectMultiplier, BuffPart.After);
        foreach (var effect in after)
            if (float.IsPositiveInfinity(effect.Duration))
                Debug.LogWarning($"{ModuleDefinition.DisplayName}: an after-ability effect has no duration, so it never ends", this);
        ship.EffectManager.SetEffects(afterBuff, after);
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(cooldown);
        stats.Add(duration);
        stats.Add(effectMultiplier);
    }
}