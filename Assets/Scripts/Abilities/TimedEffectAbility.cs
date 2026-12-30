using UnityEngine;
using System.Collections.Generic;
using System;
public class TimedEffectAbility : AbilityModule
{
    [SerializeField]
    protected ResourceStat cooldown = new ResourceStat(StatType.Cooldown,1f,0f);
    [Tooltip("0: it acts once, for instant effects (Thunder's EMP, an ExplodeEffect).")]
    [SerializeField]
    protected ResourceStat duration = new ResourceStat(StatType.Duration,1f,0f);
    [SerializeField]
    protected ScalarStat effectMultiplier = new ScalarStat(StatType.EffectMultiplier,1f,0.01f);
    [Tooltip("The buff while the ability is active. Effects without a duration last until it ends; a DelayedEffect " +
             "without one hands out its effects then (Reaper's buff after Ghost).")]
    [SerializeReference]
    [SubclassSelector]
    protected List<Effect> baseEffects = new();
    private bool isActive = false;
    // Seconds added while it's active (ExtendBuff). They run before the rest of its duration, so its bar holds still.
    private float extraTime;
    public override bool IsActivatable => !isActive && cooldown.CurrentValue == 0f;
    public override bool IsActive => isActive;
    public override float CooldownLeft => cooldown.Fraction;
    public override float DurationLeft => duration.Fraction;
    private void Update()
    {
        if (isActive)
        {
            float extra = Mathf.Min(extraTime, Time.deltaTime);
            extraTime -= extra;
            duration.Consume(Time.deltaTime - extra);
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
        extraTime = 0f;
        duration.ResetToMax();
        ship.EffectManager.SetEffects(this, EmitBuffEffects(baseEffects, effectMultiplier));
        RaiseActivatableChanged();
        RaiseActivated();
    }

    // Running already, it starts over; otherwise the cooldown is cut short.
    public override void ForceActivate()
    {
        if (isActive)
        {
            duration.ResetToMax();
            return;
        }
        cooldown.AddCurrent(-cooldown.CurrentValue);
        Activate();
    }

    public override void ExtendBuff(float seconds)
    {
        if (isActive)
            extraTime += seconds;
    }

    public override void SetCooldownLeft(float share)
    {
        cooldown.SetFraction(share);
        RaiseCooldownChanged();
        RaiseActivatableChanged();
    }

    public override void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        cooldown.ResetToMax();
        RaiseActivatableChanged();
        ship.EffectManager.EndEffects(this);
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(cooldown);
        stats.Add(duration);
        stats.Add(effectMultiplier);
    }
}