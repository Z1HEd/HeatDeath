using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// A ship's effects come in two ways: effects an owner holds (SetEffects: upgrades, abilities, ship modules,
// enemy scaling, dev shortcuts), and effects attackers put on the ship (AddHitEffect).
[RequireComponent(typeof(Ship))]
public class EffectManager : MonoBehaviour
{
    [SerializeReference] [SubclassSelector] private List<Effect> activeEffects = new List<Effect>();
    // The on-hit subset of activeEffects.
    private readonly List<Effect> hitEffects = new List<Effect>();
    // The active effects as of the last recalculation: what modules and the appearance have.
    private readonly List<Effect> appliedEffects = new List<Effect>();
    // Effects set with SetEffects, by owner (an upgrade, a module, a buff), and the owner of each.
    private readonly Dictionary<object, List<Effect>> sourcedEffects = new Dictionary<object, List<Effect>>();
    private readonly Dictionary<Effect, object> effectSources = new Dictionary<Effect, object>();
    private Ship ship;
    private bool shouldRecalculate = false;
    // The effects this frame updates: a trigger firing can add and remove effects meanwhile.
    private readonly List<Effect> updating = new List<Effect>();

    // How many kinds of debuff attackers have put on it (a slow, a stun; not marks): one of each kind at most.
    public int DebuffKinds => hitEffects.Count(e => e.IsDebuff);

    // The effect of this kind attackers have put on it; null for none.
    public Effect HitEffectOf(EffectKind kind) => hitEffects.Find(e => e.Kind == kind);

    // The kinds this ship is immune to (EffectKind.Immunity): until when, and how long the one that made it immune lasts.
    private readonly Dictionary<EffectKind, (float until, float duration)> immunities = new();

    private void Awake()
    {
        ship = GetComponent<Ship>();
    }

    private void Update()
    {
        updating.Clear();
        updating.AddRange(activeEffects);
        foreach (var effect in updating)
        {
            // Removed meanwhile: a trigger replaced its buff.
            if (!activeEffects.Contains(effect))
                continue;
            int stacks = effect.Stacks;
            if (!effect.Update(Time.deltaTime))
                RemoveEffect(effect);
            // A stack faded, which changes its strength.
            else if (effect.Stacks != stacks)
                shouldRecalculate = true;
        }

        // Every effect is asked, so each one notes its condition's new state.
        foreach (var effect in appliedEffects)
            if (effect.ConditionChanged(ship))
                shouldRecalculate = true;

        if (shouldRecalculate)
        {
            // Cleared first: effects added while reapplying (a module granting effects) need another pass.
            shouldRecalculate = false;
            ReapplyEffects();
        }
    }

    private void ReapplyEffects()
    {
        appliedEffects.Clear();
        appliedEffects.AddRange(activeEffects);
        foreach (var module in ship.ModuleManager.GetModules<ModuleBase>())
            module.UpdateEffects(appliedEffects);
        ship.Appearance.Rebuild(appliedEffects);
    }
    public void MarkDirty()
    {
        shouldRecalculate = true;
    }

    // Applies the effects to the modules now instead of on the next frame: a trigger's invincibility has to stop the
    // rest of a volley that lands in the same physics step.
    public void RecalculateNow()
    {
        shouldRecalculate = false;
        ReapplyEffects();
    }

    // Instant effects act and are never kept (see Effect.IsInstant).
    private bool ApplyIfInstant(Effect effect)
    {
        if (!effect.IsInstant)
            return false;
        effect.ApplyToShip(ship);
        return true;
    }

    private void AddEffect(Effect effect)
    {
        activeEffects.Add(effect);
        effect.ApplyToShip(ship);
        shouldRecalculate = true;
    }

    // On-hit effects: at most one of each kind (Effect.IsSameEffectAs), whichever weapons they come from. When another
    // of a kind it has lands, a stronger one takes its place and keeps its stacks, an equal one starts its time again and
    // adds a stack if it's stackable, and a weaker one does nothing. Effects that owners hold stack: see SetEffects.
    public void AddHitEffect(Effect effect)
    {
        if (ApplyIfInstant(effect) || IsImmuneTo(effect))
            return;

        Effect current = hitEffects.Find(e => e.IsSameEffectAs(effect));
        if (current == null)
            AddNewHitEffect(effect);
        else if (effect.IsStrongerThan(current))
        {
            effect.TakeStacksFrom(current);
            RemoveEffect(current);
            AddNewHitEffect(effect);
        }
        else if (current.IsStrongerThan(effect))
            return;
        else if (current.OnRepeated(effect))
            shouldRecalculate = true;

        MakeImmune(effect);
    }

    private void AddNewHitEffect(Effect effect)
    {
        hitEffects.Add(effect);
        AddEffect(effect);
    }

    // An immunity holds against effects no longer than the one that gave it, so a long stun lands through a short one's.
    private bool IsImmuneTo(Effect effect) =>
        effect.Kind != null && immunities.TryGetValue(effect.Kind, out var immunity)
        && Time.time < immunity.until && effect.Duration <= immunity.duration;

    // From when it lands until a while after it ends, so repeats can't keep it on.
    private void MakeImmune(Effect effect)
    {
        if (effect.Kind != null && effect.Kind.Immunity > 0f)
            immunities[effect.Kind] = (Time.time + effect.Duration + effect.Kind.Immunity, effect.Duration);
    }

    // Makes the owner's effects exactly these copies, so calling it again replaces them instead of adding more.
    // A copy equal to one the owner already has (same asset effect, strength, and duration) restarts the existing
    // one, so nothing is reapplied, and adds a stack if it's stackable (a trigger firing again: Spin-Up Motor). A
    // changed copy replaces the old one, and the owner's effects missing from the list are removed.
    public void SetEffects(object source, IReadOnlyList<Effect> effects)
    {
        var previous = sourcedEffects.TryGetValue(source, out List<Effect> current)
            ? new List<Effect>(current)
            : new List<Effect>();

        foreach (var effect in effects)
        {
            if (ApplyIfInstant(effect))
                continue;

            Effect old = previous.Find(e => e.Template == effect.Template);
            if (old != null)
            {
                previous.Remove(old);
                if (IsSameCopy(old, effect))
                {
                    old.Restart();
                    if (old.AddStack())
                        shouldRecalculate = true;
                    continue;
                }

                RemoveEffect(old);
            }

            if (!sourcedEffects.TryGetValue(source, out List<Effect> list))
                sourcedEffects[source] = list = new List<Effect>();
            list.Add(effect);
            effectSources[effect] = source;
            AddEffect(effect);
        }

        foreach (var leftover in previous)
            RemoveEffect(leftover);
    }

    // Removes the owner's effects: the module or upgrade that held them is gone.
    public void ClearEffects(object source) => RemoveSourced(source, false);

    // The owner's buff is over (an ability ended, a trigger's buff ran its length): its effects are removed, and those
    // that act when a buff ends do so first (a DelayedEffect hands out its after phase).
    public void EndEffects(object source) => RemoveSourced(source, true);

    private void RemoveSourced(object source, bool ending)
    {
        if (!sourcedEffects.TryGetValue(source, out List<Effect> effects))
            return;
        foreach (var effect in new List<Effect>(effects))
        {
            if (ending)
                effect.OnBuffEnded(ship);
            RemoveEffect(effect);
        }
    }

    // The owner's timed effects last this many seconds longer (a rage, for each kill).
    public void ExtendEffects(object source, float seconds)
    {
        if (sourcedEffects.TryGetValue(source, out List<Effect> effects))
            foreach (var effect in effects)
                effect.Extend(seconds);
    }

    // The same for every running effect of one kind, whoever put it on the ship.
    public void ExtendKind(EffectKind kind, float seconds)
    {
        foreach (var effect in activeEffects)
            if (effect.Kind == kind)
                effect.Extend(seconds);
    }

    // Whether it came from an attacker (AddHitEffect) rather than an owner. Known from when it's applied.
    public bool IsHitEffect(Effect effect) => hitEffects.Contains(effect);

    // Whether any effect the owner set is still running.
    public bool HasEffects(object source) => sourcedEffects.ContainsKey(source);

    // Every running effect of one class, whoever put it there: the hits still waiting to land (DelayedDamageEffect).
    public IEnumerable<T> Running<T>() where T : Effect => activeEffects.OfType<T>();

    // How long until the owner's last timed effect runs out, stacks that fade one by one included: a trigger's buff
    // length. 0 for none.
    public float LongestTimeLeft(object source)
    {
        float longest = 0f;
        if (sourcedEffects.TryGetValue(source, out List<Effect> effects))
            foreach (var effect in effects)
                if (!float.IsPositiveInfinity(effect.Duration))
                    longest = Mathf.Max(longest, effect.TotalTimeLeft);
        return longest;
    }

    // A hit is about to destroy the ship: the first trigger that fires on a lethal hit saves it (a cheat death).
    // Indexed, since firing recalculates and so rebuilds the list.
    public bool TrySaveFromDeath()
    {
        for (int i = 0; i < appliedEffects.Count; i++)
            if (appliedEffects[i] is TriggerEffect trigger && trigger.SavesFromDeath())
                return true;
        return false;
    }

    // A hit is about to land: the first trigger that blocks hits and fires cancels it (Backlash). Indexed, as above.
    public bool TryBlockHit()
    {
        for (int i = 0; i < appliedEffects.Count; i++)
            if (appliedEffects[i] is TriggerEffect trigger && trigger.BlocksHit())
                return true;
        return false;
    }

    private static bool IsSameCopy(Effect a, Effect b) =>
        a.Duration == b.Duration && !a.IsStrongerThan(b) && !b.IsStrongerThan(a);

    private void RemoveEffect(Effect effect)
    {
        hitEffects.Remove(effect);
        if (effectSources.Remove(effect, out object source))
        {
            List<Effect> list = sourcedEffects[source];
            list.Remove(effect);
            if (list.Count == 0)
                sourcedEffects.Remove(source);
        }

        if (!activeEffects.Remove(effect))
            return;

        effect.RemoveFromShip(ship);
        shouldRecalculate = true;
    }
}
