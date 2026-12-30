using System;
using UnityEngine;

// Keeps a hazard zone around its ship for as long as it runs (Nanite Cloud). The module that hands it out sets the
// zone's numbers, as a gun does for a zone its shots leave, and each event it counts lights the zone up (Clogged Guns:
// a ModuleEventEffect as the jam goes out).
[Serializable]
public class HazardZoneEffect : Effect
{
    [SerializeField] private HazardZone zonePrefab;
    [Tooltip("The zone's diameter in units, under the module's Blast Diameter modifiers.")]
    [SerializeField, Min(0.01f)] private float diameter = 6f;
    [Tooltip("The layer that detects the ships it hits: DetectEnemy (9) for the player's zones.")]
    [SerializeField] private int detectLayer = 9;

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private Ship ship;
    [NonSerialized] private HazardZone zone;
    // The module's modifiers were worked out again since the zone got its numbers.
    [NonSerialized] private bool outdated;
    [NonSerialized] private int seenEvents;

    private float Radius => module.Resolve(StatType.BlastDiameter, diameter, 0.01f) / 2f;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        zone = UnityEngine.Object.Instantiate(zonePrefab, ship.transform.position, Quaternion.identity);
        zone.Initialize(zonePrefab.CreateAttack(module), float.PositiveInfinity, Radius, detectLayer);
        seenEvents = module.EventCount(ModuleEvent.Own);
    }

    public override void RemoveFromShip(Ship target)
    {
        if (zone != null)
            UnityEngine.Object.Destroy(zone.gameObject);
    }

    public override bool Update(float delta)
    {
        if (outdated)
            zone.SetNumbers(zonePrefab.CreateAttack(module), Radius);
        outdated = false;
        int events = module.EventCount(ModuleEvent.Own);
        if (events != seenEvents)
            zone.LightUp();
        seenEvents = events;
        zone.transform.position = ship.transform.position;
        return base.Update(delta);
    }

    // It gives the module nothing. It only notes that the numbers may have changed, for the next Update: the module is
    // still collecting its modifiers here.
    public override bool IsApplicableTo(ModuleDefinition definition) => true;

    public override void ApplyToModule(ModuleBase target) => outdated |= target == module;
}
