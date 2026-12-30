using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// When a trigger fires. Serialized as integers: never renumber.
public enum TriggerMode
{
    WhenStarts = 0, // The condition starts to hold: shields just went down.
    WhileHolds = 1, // Whenever it holds and the cooldown is ready: a kill streak that keeps going keeps a buff up.
    EachEvent = 2,  // Once per event of an event condition (each kill, each hull hit), several in one frame included.
    LethalHit = 3,  // Damage that would destroy the ship (a hit, or a tick of lingering damage), if the condition
                    // (optional) holds. Firing cancels it.
    BlockHit = 4,   // Any hit about to land, if the condition (optional) holds, except lingering damage (damage over
                    // time, hazard zones). Firing cancels the whole hit: no damage, effects, or push.
    OnKill = 5      // The ship destroys something, if the condition (optional) holds then: a kill streak that only a
                    // kill can complete. It fires before the kill's scrap is paid, so scrap bonuses count for it.
}

// A condition and the effects it hands out when the condition calls for it (see TriggerMode), once per cooldown.
// A ship module or an upgrade lists it in its effects, or an ability in its buff (held while the ability runs). Either
// way the module that hands it out (the ship module, the module the upgrade is bound to, the ability) sets its numbers:
// its Cooldown modifiers the cooldown (unless it's fixed), its Duration modifiers the durations, its Trigger Count and Lifetime modifiers
// the streak it waits for (StreakCondition), and its other modifiers what instant effects release (a blast's damage, a
// repair's share). Upgrades add to a ship module's own triggers with BuffEffectsEffect, as to an ability's buff.
// Its lasting effects are its buff, which ends as a whole when its longest timed effect does: effects without a
// duration last the whole buff, and a DelayedEffect without one hands out its effects then (an after phase).
[Serializable]
public class TriggerEffect : Effect
{
    [SerializeReference, SubclassSelector] private ShipCondition condition;
    [SerializeField] private TriggerMode mode;
    [Tooltip("Seconds before it can fire again. It starts ready.")]
    [SerializeField, Min(0f)] private float cooldown = 10f;
    [Tooltip("Keeps its cooldown under its module's Cooldown modifiers: Nanite Growth's steps, which Fast Response " +
             "would speed up.")]
    [SerializeField] private bool fixedCooldown;
    [Tooltip("Handed out each time it fires. Lasting effects are its buff, which lasts as long as the longest timed " +
             "one; firing again restarts them instead of stacking. Instant effects act every time (a repair, a blast, " +
             "the ability). For an after phase, add a DelayedEffect without a duration.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    [Tooltip("Optional. While the buff runs, this ends it at once, without its after phase: an enemy's aim stops when " +
             "its weapon is stunned, and the shot it was aiming is lost.")]
    [SerializeReference, SubclassSelector] private ShipCondition interruptedBy;
    [Tooltip("As an on-hit effect, it lands through purple shields too. What it hands out follows its own rules.")]
    [SerializeField] private bool alwaysLands;

    // A copy's own state: who handed it out, its ship, and its timing.
    [NonSerialized] private ModuleBase module;
    [NonSerialized] private Ship ship;
    [NonSerialized] private float readyAt;
    [NonSerialized] private float buffEndsAt;
    [NonSerialized] private bool held;
    [NonSerialized] private int eventsSeen;

    public override bool AlwaysLands => alwaysLands;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        readyAt = float.NegativeInfinity;
        buffEndsAt = float.PositiveInfinity;
        ship.OnHitLanding += BlockHit;
        ship.OnKill += FireOnKill;
        StartWatching();
    }

    // Something else sets it off from now on (ChangeTriggerEffect). Its cooldown and its running buff go on.
    public void SetOffBy(ShipCondition newCondition, TriggerMode newMode)
    {
        if (condition == newCondition && mode == newMode)
            return;
        condition = newCondition;
        mode = newMode;
        StartWatching();
    }

    // What its asset says sets it off again.
    public void SetOffAsBefore()
    {
        var original = (TriggerEffect)Template;
        SetOffBy(original.condition, original.mode);
    }

    // Whatever already holds or happened by now doesn't count: Bulwark's shields are always down.
    private void StartWatching()
    {
        held = condition != null && Holds();
        eventsSeen = condition is EventCondition events ? events.Count(ship) : 0;
        if (mode == TriggerMode.EachEvent && condition is not EventCondition)
            Debug.LogWarning($"{ship.name}: a trigger firing on each event needs an event condition", ship);
    }

    // Its buff goes with it, after phase included (the module that handed it out is gone).
    public override void RemoveFromShip(Ship target)
    {
        target.OnHitLanding -= BlockHit;
        target.OnKill -= FireOnKill;
        target.EffectManager.ClearEffects(this);
    }

    public override bool Update(float delta)
    {
        bool running = base.Update(delta);
        if (BuffRunning && interruptedBy != null && interruptedBy.Holds(ship))
        {
            buffEndsAt = float.PositiveInfinity;
            ship.EffectManager.ClearEffects(this);
        }
        else if (Time.time >= buffEndsAt)
        {
            buffEndsAt = float.PositiveInfinity;
            ship.EffectManager.EndEffects(this);
        }

        if (condition == null || mode is TriggerMode.LethalHit or TriggerMode.BlockHit or TriggerMode.OnKill)
            return running;

        if (mode == TriggerMode.EachEvent)
        {
            int count = condition is EventCondition events ? events.Count(ship) : eventsSeen;
            // A count that starts again (a module replaced by its evolution) counts on from there.
            eventsSeen = Math.Min(eventsSeen, count);
            for (; eventsSeen < count; eventsSeen++)
                TryFire();
            return running;
        }

        bool holds = Holds();
        bool starts = holds && !held;
        held = holds;
        if (mode == TriggerMode.WhileHolds ? holds : starts)
            TryFire();
        return running;
    }

    // Asked by the core when a hit would destroy the ship. Firing saves it: the core leaves it at 1 hull.
    public bool SavesFromDeath() =>
        mode == TriggerMode.LethalHit && (condition == null || Holds()) && TryFire();

    // Firing blocks the hit: the ship takes nothing from it.
    private void BlockHit(IncomingHit hit)
    {
        if (mode == TriggerMode.BlockHit && !hit.Blocked && (condition == null || Holds()) && TryFire())
            hit.Block();
    }

    private void FireOnKill()
    {
        if (mode == TriggerMode.OnKill && (condition == null || Holds()))
            TryFire();
    }

    // Fires if its cooldown is ready: when its condition calls for it, or when its module's buff is started
    // (ModuleBase.StartBuff).
    public bool TryFire()
    {
        if (Time.time < readyAt)
            return false;
        // Chain Grappler's chain after a ram that killed: nothing to chain, so it stays ready.
        if (!effects.All(effect => effect == null || effect.HasTarget(ship)))
            return false;
        readyAt = Time.time + (module != null && !fixedCooldown ? module.Resolve(StatType.Cooldown, cooldown) : cooldown);

        List<Effect> buff = Emit(effects);
        bool lasting = buff.Exists(effect => !effect.IsInstant);
        bool timed = buff.Exists(effect => !effect.IsInstant && !float.IsPositiveInfinity(effect.Duration));
        if (lasting && !timed)
            Debug.LogWarning($"{ship.name}: a triggered buff has no timed effect to set its length, so it ends at once", ship);

        ship.EffectManager.SetEffects(this, buff);
        // As long as its longest timed effect, stacks that fade one by one included (Spin-Up Motor's wind-down).
        buffEndsAt = Time.time + ship.EffectManager.LongestTimeLeft(this);
        // At once, not on the next frame: an invincibility it grants has to stop the rest of a volley.
        ship.EffectManager.RecalculateNow();
        return true;
    }

    // Its running buff lasts this many seconds longer.
    public void ExtendBuff(float seconds)
    {
        if (!BuffRunning)
            return;
        ship.EffectManager.ExtendEffects(this, seconds);
        buffEndsAt += seconds;
    }

    private bool BuffRunning => !float.IsPositiveInfinity(buffEndsAt);

    private bool Holds() => condition.Holds(ship, module);

    // Through the module. What upgrades add to a module's buffs goes only to the module's own triggers: another
    // upgrade's trigger would set it off as well (each chained enemy's repair set off Chain Field again), and an
    // ability's buff has it already (Juggernaut's chain rams). Plain copies if no module handed it out.
    private List<Effect> Emit(List<Effect> templates)
    {
        if (module == null)
            return templates.Where(e => e != null).Select(e => e.Copy()).ToList();
        return module.Owns(this) ? module.EmitBuffEffects(templates, 1f) : module.EmitEffects(templates);
    }

    public override bool IsAtLeastAsStrongAs(Effect other) =>
        other is not TriggerEffect o || AreAtLeastAsStrong(effects, o.effects);

    // Stacks and multipliers reach what it hands out, each by its own Stacking.
    protected override Effect Stacked(float times)
    {
        var copy = (TriggerEffect)base.Stacked(times);
        copy.effects = effects.Where(e => e != null).Select(e => e.Copy(times)).ToList();
        return copy;
    }
}
