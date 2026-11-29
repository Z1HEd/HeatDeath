using System;
using System.Collections.Generic;
using UnityEngine;

// When a Reaction reacts to its condition.
public enum ReactionMode
{
    WhenStarts = 0, // The condition starts to hold: shields just went down.
    WhileHolds = 1, // Whenever it holds and the cooldown is ready: a kill streak that keeps going keeps a buff up.
    EachEvent = 2   // Once per event of an event condition (each kill, each hull hit), several in one frame included.
}

// Runs its responses when its condition calls for it (see ReactionMode), but only while the cooldown is ready, which
// each reaction restarts. With a cooldown shorter than a timed buff, the buff refreshes before it ends.
[Serializable]
public class Reaction : ShipModuleFeature
{
    [SerializeReference, SubclassSelector] private ShipCondition condition;
    [SerializeField] private ReactionMode mode;
    [SerializeField] private ResourceStat cooldown = new(StatType.Cooldown, 10f, 0f);
    [SerializeReference, SubclassSelector] private List<ReactionResponse> responses = new();

    private bool held;
    private int eventsSeen;

    // Starts ready. Whatever already holds or happened when the module is installed doesn't count: Bulwark's shields
    // are always down.
    public override void OnStart(ShipModule module)
    {
        cooldown.Consume(cooldown.MaxValue);
        held = condition != null && condition.Holds(module.Ship);
        eventsSeen = condition is EventCondition events ? events.Count(module.Ship) : 0;
        if (mode == ReactionMode.EachEvent && condition is not EventCondition)
            Debug.LogWarning($"{module.ModuleDefinition.DisplayName}: a reaction to each event needs an event condition", module);
    }

    public override void Tick(ShipModule module, float deltaTime)
    {
        cooldown.Consume(deltaTime);
        foreach (var response in responses)
            response?.Tick(module);
        if (condition == null)
            return;

        if (mode == ReactionMode.EachEvent)
        {
            int count = condition is EventCondition events ? events.Count(module.Ship) : eventsSeen;
            for (; eventsSeen < count; eventsSeen++)
                TryReact(module);
            return;
        }

        bool holds = condition.Holds(module.Ship);
        bool starts = holds && !held;
        held = holds;
        if (mode == ReactionMode.WhileHolds ? holds : starts)
            TryReact(module);
    }

    private void TryReact(ShipModule module)
    {
        if (cooldown.CurrentValue > 0f)
            return;

        cooldown.ResetToMax();
        foreach (var response in responses)
            response?.Run(module);
    }

    public override void OnDestroy(ShipModule module)
    {
        foreach (var response in responses)
            response?.OnDestroy(module);
    }

    public override void CollectStats(List<IStat> stats)
    {
        stats.Add(cooldown);
        foreach (var response in responses)
            response?.CollectStats(stats);
    }
}
