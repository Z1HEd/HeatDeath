using System;
using UnityEngine;

// Makes the module that hands it out work faster (its Time Scale) for each enemy near its ship (Nanite Cloud).
[Serializable]
public class SpeedPerEnemyEffect : Effect
{
    // Counting them every frame would be a waste.
    private const float CountInterval = 0.2f;

    [Tooltip("Within a circle this many units across, under the module's Blast Diameter modifiers, like a zone it keeps " +
             "around the ship (HazardZoneEffect).")]
    [SerializeField, Min(0f)] private float diameter = 6f;
    [SerializeField] private LayerMask enemies;
    [Tooltip("Percent faster for each enemy, under the module's Effect Multiplier modifiers (Hunting Swarm takes it away).")]
    [SerializeField] private float percent = 20f;
    [SerializeField, Min(0)] private int maxCounted = 5;

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private Ship ship;
    [NonSerialized] private float untilNextCount;
    // The bonus for the enemies counted last, and the one the module has.
    [NonSerialized] private float bonus, appliedBonus;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship target) => ship = target;

    public override bool Update(float delta)
    {
        untilNextCount -= delta;
        if (untilNextCount <= 0f)
        {
            untilNextCount = CountInterval;
            float reach = module.Resolve(StatType.BlastDiameter, diameter) / 2f;
            int near = RangeDetector.HittablesAround(ship.transform.position, reach, enemies).Count;
            bonus = Mathf.Min(near, maxCounted) * module.Resolve(StatType.EffectMultiplier, percent);
        }
        return base.Update(delta);
    }

    public override bool ConditionChanged(Ship target) => bonus != appliedBonus;

    public override bool IsApplicableTo(ModuleDefinition definition) => true;

    public override void ApplyToModule(ModuleBase target)
    {
        if (target != module)
            return;
        appliedBonus = bonus;
        module.AddModifier(StatType.TimeScale, new StatModifier(0f, bonus));
    }
}
