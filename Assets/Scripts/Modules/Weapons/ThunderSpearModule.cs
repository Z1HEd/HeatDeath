using System.Collections.Generic;
using UnityEngine;

// Thunder Spear: locks onto the enemy in range with the highest max shields (the closest of equals) and holds it
// until it dies or leaves range. Chain targets beyond the first strike it again instead of jumping, each bolt weaker.
public class ThunderSpearModule : TeslaModule
{
    [Header("Thunder Spear")]
    [Tooltip("Seconds between the bolts of one strike.")]
    [SerializeField] private float boltInterval = 0.1f;

    private IHittable lockedTarget;

    protected override void Awake()
    {
        base.Awake();
        rangeDetector.OnTargetExitedRange += OnTargetExitedRange;
    }

    protected override IHittable PickTarget()
    {
        if (lockedTarget == null || lockedTarget.IsDead || !lockedTarget.IsTargetable)
            lockedTarget = MostShieldedInRange();
        return lockedTarget;
    }

    protected override void Strike(IHittable target, Attack attack)
    {
        StartCoroutine(RepeatStrikes(attack, boltInterval, (_, each) =>
        {
            if (target == null || target.IsDead)
                return false;

            var bolt = new List<IHittable> { target };
            ApplyChainDamage(bolt, each);
            ShowLightning(bolt);
            return true;
        }));
    }

    private IHittable MostShieldedInRange()
    {
        IHittable best = null;
        int bestShields = -1;
        float bestSqr = float.MaxValue;
        foreach (IHittable target in rangeDetector.Targets)
        {
            if (target.IsDead)
                continue;

            int shields = Mathf.RoundToInt(target.MaxShields);
            float sqr = (target.transform.position - transform.position).sqrMagnitude;
            if (shields > bestShields || (shields == bestShields && sqr < bestSqr))
            {
                best = target;
                bestShields = shields;
                bestSqr = sqr;
            }
        }
        return best;
    }

    private void OnTargetExitedRange(IHittable target)
    {
        if (target == lockedTarget)
            lockedTarget = null;
    }
}
