using System.Collections.Generic;
using UnityEngine;

// Ball Lightning: a Tesla that doesn't aim. Every cooldown it fires orbs straight ahead that fly fast, and crawl for as
// long as any enemy is within their reach (the weapon's range). Each strike hits up to Chain Targets ships within that
// reach, closest first, each with its own bolt, so the Tesla's upgrades keep working.
public class BallLightningModule : TeslaModule
{
    [Header("Ball Lightning")]
    [SerializeField] private BallLightningOrb orbPrefab;
    [SerializeField] private ScalarStat orbSpeed = new ScalarStat(StatType.ProjectileSpeed, 6f, 0f);
    [Tooltip("The longest an orb lasts, in seconds. It ends sooner once it leaves the play area, so this only ends " +
             "orbs in test scenes, which have none.")]
    [SerializeField] private ScalarStat orbLifetime = new ScalarStat(StatType.Lifetime, 15f, 0.1f);
    [Tooltip("Orbs per shot, in a fan centred straight ahead (Twin Orbs). Rounded down.")]
    [SerializeField] private ScalarStat orbCount = new ScalarStat(StatType.ProjectileDirections, 1f, 1f);
    [Tooltip("Degrees between the orbs of one shot.")]
    [SerializeField, Min(0f)] private float orbSpacing = 30f;
    [Tooltip("Seconds between an orb's strikes.")]
    [SerializeField, Min(0.05f)] private float strikeInterval = 0.5f;
    [Tooltip("The orb's speed while it's striking, as a share of its full speed.")]
    [SerializeField, Range(0f, 1f)] private float strikingSpeedShare = 0.25f;
    [Tooltip("The orb's knockback pulls each enemy within its reach toward its centre, in full at its edge, and shoves " +
             "it along the orb's flight by this share of it (Magnetic Orb).")]
    [SerializeField, Min(0f)] private float shove = 0.5f;
    [Tooltip("Each ship a strike hits rolls these at this chance (the built-in slow), next to the weapon's own.")]
    [SerializeField, Range(0f, 1f)] private float strikeEffectChance = 0.25f;
    [SerializeReference, SubclassSelector] private List<Effect> strikeEffects = new();

    // Fires whenever it's ready, with or without enemies in front: it never aims.
    protected override void Operate()
    {
        if (!CanFire || orbPrefab == null)
            return;

        Fire();
        Vector2 ahead = (firePoint.position - transform.position).normalized;
        // Everything the orbs strike with is fixed now, like any attack, so they keep going after their weapon is gone.
        Attack attack = CreateAttack(firePoint.position, GetHitEffects(strikeEffectChance, strikeEffects));
        int orbs = Mathf.FloorToInt(orbCount);
        for (int i = 0; i < orbs; i++)
        {
            // Spread evenly around straight ahead: 3 orbs fly at -30°, 0° and 30°.
            float angle = (i - (orbs - 1) / 2f) * orbSpacing;
            Vector2 direction = Quaternion.AngleAxis(angle, Vector3.forward) * ahead;
            BallLightningOrb orb = Instantiate(orbPrefab, firePoint.position, Quaternion.identity);
            // Each orb its own copy of the attack: it remembers what that orb struck.
            orb.Launch(attack.Copy(), Look(), TargetMask, direction, orbSpeed, strikingSpeedShare, orbLifetime,
                strikeInterval, Mathf.FloorToInt(chainTargets), range, shove);
        }
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);
        stats.Add(orbSpeed);
        stats.Add(orbLifetime);
        stats.Add(orbCount);
    }
}
