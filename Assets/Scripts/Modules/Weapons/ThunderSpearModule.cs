using System.Collections.Generic;
using UnityEngine;

// Thunder Spear: holds onto the enemy with the most max shields (its prefab's priority, without retarget) until it
// dies, leaves range, or can't be targeted. Chain targets beyond the first strike it again instead of jumping, each
// bolt weaker.
public class ThunderSpearModule : TeslaModule
{
    [Header("Thunder Spear")]
    [Tooltip("Seconds between the bolts of one strike.")]
    [SerializeField] private float boltInterval = 0.1f;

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
}
