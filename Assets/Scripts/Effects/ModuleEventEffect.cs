using System;

// Instant: counts an event for the module that handed it out (ModuleBase.RecordEvent), so triggers on
// ModuleEventCondition act once per event. As an on-hit effect it counts each ship the module hits (Leech Field).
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
