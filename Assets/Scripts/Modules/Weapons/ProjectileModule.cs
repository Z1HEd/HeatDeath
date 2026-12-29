using UnityEngine;
using System.Collections.Generic;

public class ProjectileModule : WeaponModule
{
    [Header("Projectiles")]
    [SerializeField] protected Projectile projectilePrefab;
    [SerializeField] protected ScalarStat projectileSpeed = new ScalarStat(StatType.ProjectileSpeed, 20f, 0f);
    [Tooltip("Enemies a shot passes through before it ends. -1: all of them.")]
    [SerializeField] protected ScalarStat projectilePiercing = new ScalarStat(StatType.ProjectilePiercing, 0f, -1f);
    [SerializeField] protected ScalarStat projectileCount = new ScalarStat(StatType.ProjectileCount, 1f, 1f);
    [SerializeField] protected ScalarStat projectileSpread = new ScalarStat(StatType.ProjectileSpread, 0f, 0f);
    [Tooltip("The whole volley fires this many times, in evenly spaced directions from the aim. Rounded down.")]
    [SerializeField] protected ScalarStat projectileDirections = new ScalarStat(StatType.ProjectileDirections, 1f, 1f);
    [Tooltip("Degrees the directions spread over: 360 or more goes around the circle, less is a fan centred on the aim.")]
    [SerializeField] protected ScalarStat directionArc = new ScalarStat(StatType.DirectionArc, 360f, 0f);
    [Tooltip("Percent chance, on each hit, that the shot bounces on to the closest enemy within Ricochet Range that " +
             "it hasn't hit yet (Ricochet). Each bounce rolls again.")]
    [SerializeField] protected ScalarStat ricochetChance = new ScalarStat(StatType.RicochetChance, 0f, 0f);
    [SerializeField, Min(0f)] private float ricochetRange = 4f;
    [Tooltip("Explosive shots only: the diameter of each blast.")]
    [SerializeField] private ScalarStat blastDiameter = new ScalarStat(StatType.BlastDiameter, 1f, 0f);
    [Tooltip("Shots that move toward enemies on their own (homing missiles, drifting mines): how far each looks for one.")]
    [SerializeField] private ScalarStat seekingRange = new ScalarStat(StatType.SeekingRange, 1f, 0f);
    [Tooltip("The gun with a shot ready and without one (missile launchers). Leave both empty to keep its sprite.")]
    [SerializeField] private Sprite loadedSprite;
    [SerializeField] private Sprite emptySprite;
    private SpriteRenderer spriteRenderer;

    public float Piercing => projectilePiercing;
    public float RicochetChance => ricochetChance;
    public float RicochetRange => ricochetRange;
    public float BlastDiameter => blastDiameter;
    public float SeekingRange => seekingRange;
    // How its homing shots fly to their target, from an effect (ProjectileRouteEffect); null for straight at it.
    public ProjectileRoute Route { get; set; }

    protected override void Awake()
    {
        base.Awake();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    protected override void ClearGranted()
    {
        base.ClearGranted();
        Route = null;
    }

    protected override void Update()
    {
        base.Update();
        // The shot shows once the gun is half reloaded.
        if (loadedSprite != null)
            spriteRenderer.sprite = CooldownLeft < 0.5f ? loadedSprite : emptySprite;

        IHittable target = PickTarget();
        AimAt(target);
        if (target != null && CanFire)
            Fire();
    }

    protected override void Fire()
    {
        base.Fire();
        if (projectilePrefab == null)
        {
            Debug.LogWarning("Projectile prefab not assigned on " + gameObject.name);
            return;
        }
        SpawnProjectiles(firePoint.position, (firePoint.position - transform.position).normalized);
    }

    // Projectiles in each direction of a volley.
    protected virtual int ShotsPerDirection => Mathf.Max(1, Mathf.FloorToInt(projectileCount));

    // The volley, in each of the Projectile Directions. Its attack is worked out once, and each projectile carries a copy.
    protected virtual void SpawnProjectiles(Vector3 position, Vector3 aimDirection)
    {
        Attack attack = CreateAttack(position);
        int count = ShotsPerDirection;
        int directions = Mathf.Max(1, Mathf.FloorToInt(projectileDirections));
        for (int d = 0; d < directions; d++)
        {
            Vector3 volleyDirection = Quaternion.AngleAxis(DirectionAngle(d, directions), Vector3.forward) * aimDirection;
            for (int i = 0; i < count; i++)
                SpawnProjectile(attack.Copy(), position, volleyDirection, d, directions);
        }
    }

    // One projectile, turned off its direction by up to half the spread. It flies in the volley's direction number
    // `direction` of `directions` (for OnProjectileSpawned).
    private void SpawnProjectile(Attack attack, Vector3 position, Vector3 aimDirection, int direction, int directions)
    {
        Vector3 shotDirection = Quaternion.AngleAxis(GetSpreadAngleOffset(projectileSpread), Vector3.forward) * aimDirection;
        Projectile projectile = Instantiate(projectilePrefab, position, Quaternion.identity);
        projectile.gameObject.layer = DetectLayer;
        projectile.Initialize(shotDirection, projectileSpeed, this, attack);
        OnProjectileSpawned(projectile, direction, directions);
    }

    // Evenly spaced: around the whole circle at 360° or more (8 directions: every 45°), otherwise a fan centred on the
    // aim whose outer directions sit on the arc's edges (3 over 45°: -22.5°, 0°, 22.5°).
    private float DirectionAngle(int index, int directions)
    {
        if (directions <= 1)
            return 0f;

        float arc = Mathf.Max(0f, directionArc);
        if (arc >= 360f)
            return 360f / directions * index;
        return -arc / 2f + arc / (directions - 1) * index;
    }

    // After Initialize, with which of the volley's directions it flies in (ProjectileDirections; 0 is the rightmost of
    // a fan).
    protected virtual void OnProjectileSpawned(Projectile projectile, int direction, int directions) { }

    private static float GetSpreadAngleOffset(float spreadDegrees)
    {
        if (spreadDegrees <= 0f)
            return 0f;

        float halfSpread = spreadDegrees * 0.5f;
        return Random.Range(-halfSpread, halfSpread);
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(projectileSpeed);
        stats.Add(projectilePiercing);
        stats.Add(projectileCount);
        stats.Add(projectileSpread);
        stats.Add(ricochetChance);
        stats.Add(projectileDirections);
        stats.Add(directionArc);
        stats.Add(blastDiameter);
        stats.Add(seekingRange);
    }

}