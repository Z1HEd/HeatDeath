using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    [SerializeField] private GameObject sparksPrefab;
    [Tooltip("Explosive shots only: left where the shot explodes, sized by its blast. Leave empty for none.")]
    [SerializeField] private HazardZone hazardPrefab;
    [Tooltip("Electric shots: lightning over the hull of each target hit, as after a Tesla strike. Leave empty for none.")]
    [SerializeField] private Material shockMaterial;
    [SerializeField, Min(0f)] private float shockDuration = 0.2f;
    [Tooltip("How often the shock's strands re-roll, in seconds.")]
    [SerializeField, Min(0.01f)] private float shockJitter = 0.03f;

    [SerializeField, Range(0f, 1f)]
    [Tooltip("How much the spark direction leans toward the surface normal vs. continuing along the bullet's travel direction. 0 = pure travel direction, 1 = pure normal.")]
    private float sparkNormalBias = 0.3f;

    // The attack it carries, fired with it. It moves the attack on as it hits: from where it is, one more enemy hit
    // each time (pierce). The on-hit effects are rolled again on every hit, so each ship it pierces and each blast it
    // sets off rolls.
    public Attack Attack { get; protected set; }
    protected Rigidbody2D rb;
    protected SpriteRenderer spriteRenderer;
    public bool IsDead { get; protected set; }
    private int remainingPierceHits;
    private bool hasInfinitePierce;
    // Ricochet, from the weapon as fired: the chance per hit (0-1) and how far it looks. And the targets the shot has
    // struck, so it never hits one twice.
    private float ricochetChance;
    private float ricochetRange;
    private readonly HashSet<IHittable> struck = new HashSet<IHittable>();
    // What the hazard zone's ticks hit with, made by the weapon as it fires, as the shot's attack is; null without a
    // zone.
    private Attack hazardAttack;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    // Direction apart from speed, so a projectile with speed 0 (a laser) still knows where it points.
    public virtual void Initialize(Vector2 direction, float speed, ProjectileModule sourceModule)
    {
        if (rb != null)
            rb.linearVelocity = direction * speed;

        Attack = sourceModule.CreateAttack(transform.position);
        hazardAttack = hazardPrefab != null ? hazardPrefab.CreateAttack(sourceModule) : null;
        ConfigurePiercing(sourceModule.Piercing);
        ricochetChance = sourceModule.RicochetChance / 100f;
        ricochetRange = sourceModule.RicochetRange;
        struck.Clear();
    }

    private void ConfigurePiercing(float piercing)
    {
        if (piercing < 0f)
        {
            hasInfinitePierce = true;
            remainingPierceHits = 0;
            return;
        }

        hasInfinitePierce = false;
        remainingPierceHits = Mathf.Max(0, Mathf.FloorToInt(piercing));
    }

    // Stops and hides the shot, and removes it once its trail and effects have faded.
    public void Kill()
    {
        if (IsDead)
            return;

        IsDead = true;
        rb.linearVelocity = Vector3.zero;
        spriteRenderer.enabled = false;
        StartCoroutine(DestroyAfterFade());
    }

    private IEnumerator DestroyAfterFade()
    {
        yield return new WaitForSeconds(0.2f);
        Destroy(gameObject);
    }

    // What the shot does to what it runs into: damage here, a blast for an explosive shot.
    protected virtual void Strike(IHittable target, Collider2D collision)
    {
        // From where it is, pushing along its flight. A laser has no velocity, and no knockback either.
        Attack.From = transform.position;
        DamageTaken taken = target.TakeHit(Attack, rb.linearVelocity.normalized);
        Attack.ReportHit(target, taken);
        SpawnShock(target);
        Attack.EnemiesHit++;

        SpawnSparks(collision);
    }

    private void SpawnShock(IHittable target)
    {
        if (shockMaterial == null || target.IsDead)
            return;
        ShipLightningOverlay.Spawn(target.transform, shockDuration, shockJitter, shockMaterial,
            spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder - 1);
    }

    // After an explosion: leaves the shot's hazard zone, if it has one, over the blast.
    protected void LeaveHazard(Explosion explosion)
    {
        if (hazardAttack != null)
            Instantiate(hazardPrefab, explosion.transform.position, Quaternion.identity)
                .Initialize(hazardAttack, explosion.BlastRadius, gameObject.layer);
    }

    // Each hit spends a pierce charge; the hit after the last one ends the shot.
    protected void ConsumeCharge()
    {
        if (IsDead || hasInfinitePierce)
            return;

        if (remainingPierceHits > 0)
            remainingPierceHits--;
        else
            Kill();
    }

    private void SpawnSparks(Collider2D hitCollider)
    {
        if (sparksPrefab == null)
            return;

        Vector2 incomingDir = rb.linearVelocity.sqrMagnitude > 0.0001f
            ? rb.linearVelocity.normalized
            : (Vector2)transform.right;

        Vector2 normal = transform.position - hitCollider.transform.position;

        if (normal.sqrMagnitude < 0.0001f)
            normal = -incomingDir; // degenerate fallback, still outward-ish for head-on hits
        normal.Normalize();

        Vector2 sparkDir = Vector2.Lerp(incomingDir, normal, sparkNormalBias).normalized;
        if (sparkDir.sqrMagnitude < 0.0001f)
            sparkDir = incomingDir;

        float angle = Mathf.Atan2(sparkDir.y, sparkDir.x) * Mathf.Rad2Deg;

        GameObject sparks = Instantiate(sparksPrefab, transform.position, Quaternion.Euler(0f, 0f, angle));
        sparks.transform.right = sparkDir; // align prefab's local "forward" (right) axis with spark direction
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (IsDead)
            return;

        var target = collision.GetComponent<IHittable>();
        if (target == null || target.IsDead || !struck.Add(target))
            return;

        Strike(target, collision);
        if (!Ricochet())
            ConsumeCharge();
    }

    // Rolls Ricochet. On a success the shot turns toward the closest enemy within reach that it hasn't struck, at the
    // same speed, without spending a pierce charge. Distance bonuses count the stretch it flew before the bounce.
    private bool Ricochet()
    {
        if (IsDead || ricochetChance <= 0f || Random.value >= ricochetChance)
            return false;

        foreach (IHittable next in TeslaModule.HittablesAround(transform.position, ricochetRange,
                     1 << (gameObject.layer - 2)))
        {
            if (struck.Contains(next) || !next.IsTargetable)
                continue;

            Attack.Bounce(rb.position);
            Vector2 direction = ((Vector2)next.transform.position - rb.position).normalized;
            rb.linearVelocity = direction * rb.linearVelocity.magnitude;
            OnRicochet(direction);
            return true;
        }
        return false;
    }

    // After a bounce: a shot that points along its flight turns with it.
    protected virtual void OnRicochet(Vector2 direction) { }
}