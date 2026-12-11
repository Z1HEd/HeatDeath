using System;

// Instant: counts an event for the module that handed it out (ModuleBase.RecordEvent), so triggers on
// ModuleEventCondition act once per event. In Chain Grappler's lock it counts each ship its chains take hold of
// (Chain Repairs).
[Serializable]
public class ModuleEventEffect : Effect
{
    [NonSerialized] private ModuleBase giver;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase module) => giver = module;

    public override void ApplyToShip(Ship ship)
    {
        if (giver != null)
            giver.RecordEvent();
    }
}
