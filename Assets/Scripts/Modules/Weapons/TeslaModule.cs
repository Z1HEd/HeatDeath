using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Lightning that never misses: a bolt to the closest enemy that jumps on to the closest target not yet hit. Evolutions
// that strike differently (ShockFieldModule, ThunderSpearModule) override PickTarget and Strike; one that fires
// differently (BallLightningModule) overrides Operate.
public class TeslaModule : WeaponModule
{
    // Damage, the damage types, and knockback (0: the bolt doesn't push) come from WeaponModule.
    [Header("Lightning")]
    [Tooltip("Targets one bolt hits, the first included. Evolutions repeat the strike instead. Rounded down.")]
    [SerializeField] protected ScalarStat chainTargets = new ScalarStat(StatType.ChainTargets, 3f, 1f);
    [Tooltip("The first jump reaches this share of the weapon's range, each further jump this share of the one " +
             "before.")]
    [SerializeField] protected ScalarStat chainJumpRange = new ScalarStat(StatType.ChainJumpRange, 0.6f, 0f);
    [Tooltip("Each jump, or each repeated strike, deals this share of the damage of the hit before it.")]
    [SerializeField] protected ScalarStat chainJumpDamage = new ScalarStat(StatType.ChainJumpDamage, 1f, 0f);
    [Tooltip("Percent of the Tesla's damage that an enemy it kills releases as bolts to the closest enemies around " +
             "it, without on-hit effects. Their deaths discharge again. 0: off.")]
    [SerializeField] protected ScalarStat dischargeDamage = new ScalarStat(StatType.DischargeDamage, 0f, 0f);
    [Tooltip("Enemies one discharge strikes, within the first jump's reach. Rounded down.")]
    [SerializeField] protected ScalarStat dischargeTargets = new ScalarStat(StatType.DischargeTargets, 2f, 0f);

    [Header("Visuals")]
    [SerializeField] private float lightningDuration = 0.2f;
    [Tooltip("Seconds between re-rolls of the bolt shape.")]
    [SerializeField] private float jitterInterval = 0.03f;
    [SerializeField] private Material lightningMaterial;
    [Tooltip("Lightning drawn over the hull of each target hit. Leave empty to turn it off.")]
    [SerializeField] private Material shipLightningMaterial;
    [Tooltip("Lightning for Discharge bolts, so they stand apart from the chain. Empty: the normal lightning.")]
    [SerializeField] private Material dischargeLightningMaterial;

    protected override void Awake()
    {
        base.Awake();
        gameObject.layer = DetectLayer;
    }

    protected override void Update()
    {
        base.Update();
        Operate();
    }

    // Each frame after the cooldown: aims at its target and strikes when ready.
    protected virtual void Operate()
    {
        IHittable target = PickTarget();
        if (target == null)
            return;

        AimAt(target);
        if (CanFire)
        {
            Fire();
            // One attack for the whole strike, repeats included: what it hits with doesn't change once fired.
            Strike(target, CreateAttack());
        }
    }

    protected virtual IHittable PickTarget() => rangeDetector.GetClosestTarget();

    protected virtual void Strike(IHittable target, Attack attack)
    {
        List<IHittable> chain = BuildChain(target);
        ApplyChainDamage(chain, attack);
        ShowLightning(chain);
    }

    // For evolutions that repeat their strike: Chain Targets strikes, the interval apart, each weaker by Chain Jump
    // Damage. Each strike gets its index and its own copy of the attack at its share of the damage, and returns false
    // to stop early.
    protected IEnumerator RepeatStrikes(Attack attack, float interval, Func<int, Attack, bool> strike)
    {
        int strikes = Mathf.FloorToInt(chainTargets);
        float damageScale = attack.DamageScale;
        for (int i = 0; i < strikes; i++)
        {
            if (i > 0)
                yield return new WaitForSeconds(interval);
            Attack each = attack.Copy();
            each.DamageScale = damageScale;
            if (!strike(i, each))
                yield break;
            damageScale *= chainJumpDamage;
        }
    }

    // Every hit the Tesla lands comes back here: bolts, blasts, and discharges alike.
    public override void OnHitLanded(IHittable target, in DamageTaken taken)
    {
        base.OnHitLanded(target, taken);
        if (taken.Killed && dischargeDamage > 0f && target != null)
            Discharge(target);
    }

    // The layers of the targets it hits: enemies for the player's weapons, the player for enemies'.
    protected int TargetMask => 1 << (DetectLayer - 2);

    // What can be hit on the target layers within the radius of a point, the dead left out, closest first.
    public static List<IHittable> HittablesAround(Vector2 at, float radius, int targetMask)
    {
        var found = new List<IHittable>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(at, radius, targetMask))
        {
            var target = col.GetComponent<IHittable>();
            if (target != null && !target.IsDead && !found.Contains(target))
                found.Add(target);
        }
        found.Sort((a, b) => ((Vector2)a.transform.position - at).sqrMagnitude
            .CompareTo(((Vector2)b.transform.position - at).sqrMagnitude));
        return found;
    }

    private void Discharge(IHittable killed)
    {
        Vector2 at = killed.transform.position;
        List<IHittable> targets = HittablesAround(at, range * chainJumpRange, TargetMask);

        // Fired from the enemy that died, without on-hit effects, at the discharge's share of the damage. Each bolt is
        // the first hit of its own.
        Attack discharge = CreateAttack(at, null);
        discharge.DamageScale = dischargeDamage / 100f;
        int count = Mathf.Min(targets.Count, Mathf.FloorToInt(dischargeTargets));
        for (int i = 0; i < count; i++)
        {
            IHittable target = targets[i];
            if (target.IsDead)
                continue;

            var bolt = new List<IHittable> { target };
            ShowLightning(bolt, killed.transform, dischargeLightningMaterial);
            DamageTaken taken = target.TakeHit(discharge);
            OnHitLanded(target, taken);
        }
    }

    // From the first target, each jump goes to the closest living target not yet hit, within a range that shrinks per
    // jump.
    private List<IHittable> BuildChain(IHittable first)
    {
        var chain = new List<IHittable> { first };
        float curRange = range * chainJumpRange;
        int maxTargets = Mathf.FloorToInt(chainTargets);
        while (chain.Count < maxTargets)
        {
            Vector3 lastPosition = chain[chain.Count - 1].transform.position;
            var hits = new List<Collider2D>(Physics2D.OverlapCircleAll(lastPosition, curRange, TargetMask));
            hits.RemoveAll(col =>
            {
                var target = col.GetComponent<IHittable>();
                return target == null || target.IsDead || chain.Contains(target);
            });
            if (hits.Count < 1)
                break;

            chain.Add(GetClosest(hits, lastPosition).GetComponent<IHittable>());
            curRange *= chainJumpRange;
        }

        return chain;
    }

    // The attack goes down the chain: each target is hit from the previous link (from where it was fired, for the
    // first), which sets backstab and the shield ripple, and each jump deals Chain Jump Damage of the hit before it.
    protected void ApplyChainDamage(List<IHittable> chain, Attack attack)
    {
        foreach (IHittable target in chain)
        {
            if (target == null || target.IsDead)
                continue;

            DamageTaken taken = target.TakeHit(attack);
            OnHitLanded(target, taken);
            attack.EnemiesHit++;
            attack.From = target.transform.position;
            attack.DamageScale *= chainJumpDamage;
        }
    }

    // How its bolts look, fixed when it's built: a Ball Lightning orb keeps striking with it after its weapon is gone.
    public readonly struct BoltLook
    {
        private readonly Material bolt, overHull;
        private readonly float duration, jitterInterval;
        private readonly int sortingLayerID, sortingOrder;

        public BoltLook(Material bolt, Material overHull, float duration, float jitterInterval, int sortingLayerID,
            int sortingOrder)
        {
            this.bolt = bolt;
            this.overHull = overHull;
            this.duration = duration;
            this.jitterInterval = jitterInterval;
            this.sortingLayerID = sortingLayerID;
            this.sortingOrder = sortingOrder;
        }

        // A bolt from a point to the target, and lightning over its hull.
        public void Show(Transform from, IHittable target)
        {
            if (bolt == null || target == null)
                return;
            LightningBolt.Spawn(from, from.position, target.transform, duration, jitterInterval, bolt, sortingLayerID,
                sortingOrder);
            if (overHull != null && !target.IsDead)
                ShipLightningOverlay.Spawn(target.transform, duration, jitterInterval, overHull, sortingLayerID,
                    sortingOrder);
        }
    }

    // Its bolts in the given material or the normal lightning, drawn above ships on the weapon's own sorting layer.
    protected BoltLook Look(Material material = null)
    {
        var sprite = GetComponent<SpriteRenderer>();
        int sortingLayerID = sprite != null ? sprite.sortingLayerID : 0;
        int sortingOrder = (sprite != null ? sprite.sortingOrder : 0) + 10;
        return new BoltLook(material != null ? material : lightningMaterial, shipLightningMaterial, lightningDuration,
            jitterInterval, sortingLayerID, sortingOrder);
    }

    // One bolt per hop: start (the fire point by default) -> chain[0] -> chain[1] -> ..., in the given material or
    // the normal lightning.
    protected void ShowLightning(List<IHittable> chain, Transform start = null, Material material = null)
    {
        BoltLook look = Look(material);
        Transform from = start != null ? start : firePoint;
        foreach (IHittable target in chain)
        {
            if (target == null)
                continue;
            look.Show(from, target);
            from = target.transform;
        }
    }

    Collider2D GetClosest(List<Collider2D> hits, Vector3 pos)
    {
        if (hits.Count == 0) return null;

        Collider2D closest = hits[0];
        float sqrDist = (closest.transform.position - pos).sqrMagnitude;
        foreach (Collider2D col in hits)
        {
            float currentDist = (col.transform.position - pos).sqrMagnitude;
            if (currentDist < sqrDist)
            {
                closest = col;
                sqrDist = currentDist;
            }
        }
        return closest;
    }
    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(chainTargets);
        stats.Add(chainJumpRange);
        stats.Add(chainJumpDamage);
        stats.Add(dischargeDamage);
        stats.Add(dischargeTargets);
    }
}
