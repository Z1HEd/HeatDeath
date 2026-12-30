using System;
using UnityEngine;

// The ship's one active control (Space, or its HUD button). The button follows its events.
public abstract class AbilityModule : ModuleBase
{
    protected Texture2D icon;

    public event Action<float> OnCooldownChanged;
    public event Action<float> OnDurationChanged;
    public event Action<Texture2D> OnIconChanged;
    public event Action<bool> OnActivatableChanged;
    // Each time the ability goes off, for statistics.
    public event Action OnActivated;

    // The shares of the cooldown and the duration left: 1 just after use or activation, 0 when ready or over.
    public virtual float CooldownLeft => 0f;
    public virtual float DurationLeft => 0f;
    public virtual bool IsActivatable => false;
    public virtual bool IsActive => false;

    public virtual void Activate() {}
    public virtual void Deactivate() {}
    // Starts it even while it recharges (a cheat death). Abilities without a cooldown of their own just activate.
    public virtual void ForceActivate() => Activate();
    public override void StartBuff() => Activate();
    // Sets the share of the cooldown left, for a ship rebuilt from another (core evolution). Abilities without a
    // cooldown of their own ignore it.
    public virtual void SetCooldownLeft(float share) {}
    // Nothing to take off while it runs.
    public override void Reload(float share) => SetCooldownLeft(CooldownLeft - share);

    protected void RaiseCooldownChanged() => OnCooldownChanged?.Invoke(CooldownLeft);
    protected void RaiseDurationChanged() => OnDurationChanged?.Invoke(DurationLeft);
    protected void RaiseIconChanged() => OnIconChanged?.Invoke(icon);
    protected void RaiseActivatableChanged() => OnActivatableChanged?.Invoke(IsActivatable);
    // Each use is also an event the ability counts (AbilityActiveCondition).
    protected void RaiseActivated()
    {
        RecordEvent();
        OnActivated?.Invoke();
    }
}
