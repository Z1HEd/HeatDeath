using System;

// Instant: starts the buff of the module that hands it out, if its cooldown is ready. In an upgrade's trigger, one more
// way to start it (Provoked: a hit on the hull starts the rage).
[Serializable]
public class StartBuffEffect : Effect
{
    [NonSerialized] private ModuleBase module;

    public override bool IsInstant => true;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship ship)
    {
        if (module != null)
            module.StartBuff();
    }
}
