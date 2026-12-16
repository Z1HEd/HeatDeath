using System.Collections.Generic;
using UnityEngine;

// Ball Lightning: a Tesla that doesn't aim. Every cooldown it fires an orb straight ahead that flies fast, and crawls
// for as long as any enemy is within its reach (Range × Chain Jump Range). Each strike hits up to Chain Targets ships
// within that reach, closest first, each with its own bolt, so the Tesla's upgrades keep working.
public class BallLightningModule : TeslaModule
{
    [Header("Ball Lightning")]
    [SerializeField] private BallLightningOrb orbPrefab;
    [SerializeField] private ScalarStat orbSpeed = new ScalarStat(StatType.ProjectileSpeed, 6f, 0f);
    [Tooltip("The longest an orb lasts, in seconds; it also ends once it leaves the play area.")]
    [SerializeField] private ScalarStat orbLifetime = new ScalarStat(StatType.Lifetime, 4f, 0.1f);
    [Tooltip("Seconds between an orb's strikes.")]
    [SerializeField, Min(0.05f)] private float strikeInterval = 0.5f;
    [Tooltip("The orb's speed while it's striking, as a share of its full speed.")]
    [SerializeField, Range(0f, 1f)] private float strikingSpeedShare = 0.25f;
    [Tooltip("Each ship a strike hits rolls these at this chance (the built-in slow), next to the weapon's own.")]
    [SerializeField, Range(0f, 1f)] private float strikeEffectChance = 0.25f;
    [SerializeReference, SubclassSelector] private List<Effect> strikeEffects = new();

    // Fires whenever it's ready, with or without enemies in front: it never aims.
    protected override void Operate()
    {
        if (!CanFire || orbPrefab == null)
            return;

        Fire();
        Vector2 direction = (firePoint.position - transform.position).normalized;
        BallLightningOrb orb = Instantiate(orbPrefab, firePoint.position, Quaternion.identity);
        // Everything the orb strikes with is fixed now, like any attack, so it keeps going after its weapon is gone.
        Attack attack = CreateAttack(firePoint.position, GetHitEffects(strikeEffectChance, strikeEffects));
        orb.Launch(attack, Look(), TargetMask, direction, orbSpeed, strikingSpeedShare, orbLifetime, strikeInterval,
            Mathf.FloorToInt(chainTargets), range * chainJumpRange);
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);
        stats.Add(orbSpeed);
        stats.Add(orbLifetime);
    }
}
