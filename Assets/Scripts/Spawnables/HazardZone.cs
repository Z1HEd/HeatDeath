using System.Collections.Generic;
using UnityEngine;

// A lingering area left by an explosive shot (Nuke's toxic cloud, the Cinder's slag), or kept around a ship
// (HazardZoneEffect: Nanite Cloud). Each tick it hits every enemy inside with the attack its module made from its stats,
// credited to that module: lingering damage, like damage over time (DamageOverTimeEffect), under the module's plain
// modifiers and not its hit bonuses. It hurts enemies only and fades out over its life.
// The prefab's sprite is a circle 1 unit across; the zone scales it to its radius.
public class HazardZone : MonoBehaviour
{
    private static readonly int LitAtId = Shader.PropertyToID("_LitAt");

    [Tooltip("Seconds it lasts. The weapon's Duration modifiers change it (Fallout).")]
    [SerializeField] private float duration = 4f;
    [Tooltip("Damage is per second, with its own damage types. Knockback and backstab angle do nothing: a tick never " +
             "pushes and comes from nowhere.")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("Put on every enemy inside, again with each tick (every 0.2 s), so give them durations a bit longer than " +
             "that: Nanite Cloud's nanites.")]
    [SerializeReference, SubclassSelector] private List<Effect> hitEffects = new();
    [Tooltip("How strongly the on-hit effects upgrades grant its module come with each tick. 0, none, for most: a tick " +
             "isn't a hit. Phase Walker's upgrades mark the enemies it touches.")]
    [SerializeField, Range(0f, 1f)] private float grantedShare;
    [Tooltip("The zone's radius as a share of the blast that left it.")]
    [SerializeField] private float radiusOfBlast = 1f;
    [Tooltip("Seconds the cloud takes to spread from half size and thicken after the blast. Looks only: it hurts at " +
             "its full radius from the start.")]
    [SerializeField] private float spreadTime = 0.6f;

    private Attack attack;
    private float radius;
    private int targetMask;
    private float age;
    // Time since the last tick, and where the zone was then.
    private float sinceTick;
    private Vector2 lastTickAt;
    private SpriteRenderer spriteRenderer;
    private Color baseColor;
    private readonly HashSet<IHittable> hitThisTick = new();

    // What its ticks hit with, made by a weapon as it fires (ProjectileExplosive), as the shot's own attack is, or by the
    // module that keeps the zone.
    public Attack CreateAttack(ModuleBase module) =>
        Attack.ForTicks(hitterStats.ResolvedUnder(module.Modifiers.WithoutHitBonuses()), module,
            module.EmitHitEffects(hitEffects, grantedShare));

    // How long it lasts when this weapon leaves it, fixed as the weapon fires, like its attack.
    public float DurationFrom(WeaponModule weapon) => weapon.Resolve(StatType.Duration, duration);

    // attack: from CreateAttack; the zone keeps its own copy. duration: from DurationFrom.
    public void Initialize(Attack attack, float duration, float blastRadius, int detectLayer)
    {
        SetNumbers(attack, blastRadius);
        lastTickAt = transform.position;
        this.duration = duration;
        // The shot's detect layer is two above the layer of the ships it hits, as for explosions.
        targetMask = 1 << (detectLayer - 2);
        transform.localScale = Vector3.one * radius * 2f;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        baseColor = spriteRenderer.color;
    }

    // Again for a zone a module keeps, when that module's numbers change.
    public void SetNumbers(Attack attack, float blastRadius)
    {
        this.attack = attack.Copy();
        radius = blastRadius * radiusOfBlast;
    }

    // Looks only: tells the zone's shader when to light up (_LitAt, on the clock of its _Time), if it can.
    public void LightUp()
    {
        var block = new MaterialPropertyBlock();
        spriteRenderer.GetPropertyBlock(block);
        block.SetFloat(LitAtId, Time.time);
        spriteRenderer.SetPropertyBlock(block);
    }

    private void Update()
    {
        for (int due = DamageOverTimeEffect.TicksIn(ref sinceTick, Mathf.Min(Time.deltaTime, duration - age));
             due > 0; due--)
            Tick();

        age += Time.deltaTime;
        if (age >= duration)
        {
            Destroy(gameObject);
            return;
        }
        float spread = spreadTime > 0f ? Mathf.SmoothStep(0f, 1f, age / spreadTime) : 1f;
        transform.localScale = Vector3.one * radius * 2f * Mathf.Lerp(0.5f, 1f, spread);
        spriteRenderer.color = new Color(baseColor.r, baseColor.g, baseColor.b,
            baseColor.a * spread * (1f - age / duration));
    }

    // Hits everything the zone passed over since the last tick, so a fast ship's zone skips nobody: a circle, drawn out
    // into a capsule along the way it moved. A target can have several colliders on its layer: each is hit once per
    // tick.
    private void Tick()
    {
        Vector2 now = transform.position, way = now - lastTickAt;
        var size = new Vector2(way.magnitude + radius * 2f, radius * 2f);
        float angle = Vector2.SignedAngle(Vector2.right, way);

        hitThisTick.Clear();
        foreach (var collider in Physics2D.OverlapCapsuleAll(lastTickAt + way / 2f, size, CapsuleDirection2D.Horizontal,
                     angle, targetMask))
        {
            var target = collider.GetComponent<IHittable>();
            if (target != null && !target.IsDead && hitThisTick.Add(target))
                attack.ReportHit(target, target.TakeHit(attack));
        }
        lastTickAt = now;
    }
}
