using System.Collections.Generic;
using UnityEngine;

// A lingering area left by an explosive shot (Nuke's toxic cloud, the Cinder's slag). Each tick it hits every enemy
// inside with the attack the weapon made from its stats when it fired, credited to that weapon: lingering damage, like
// damage over time (DamageOverTimeEffect), under the weapon's plain modifiers and not its hit bonuses. It hurts enemies
// only and fades out over its life.
// The prefab's sprite is a circle 1 unit across; the zone scales it to its radius.
public class HazardZone : MonoBehaviour
{
    [Tooltip("Seconds it lasts. The weapon's Duration modifiers change it (Fallout).")]
    [SerializeField] private float duration = 4f;
    [Tooltip("Damage is per second, with its own damage types. Knockback and backstab angle do nothing: a tick never " +
             "pushes and comes from nowhere.")]
    [SerializeField] private HitterStats hitterStats = new HitterStats(0f, 0f);
    [Tooltip("The zone's radius as a share of the blast that left it.")]
    [SerializeField] private float radiusOfBlast = 1f;
    [Tooltip("Seconds the cloud takes to spread from half size and thicken after the blast. Looks only: it hurts at " +
             "its full radius from the start.")]
    [SerializeField] private float spreadTime = 0.6f;

    private Attack attack;
    private float radius;
    private int targetMask;
    private float age;
    // Time since the last tick.
    private float sinceTick;
    private SpriteRenderer spriteRenderer;
    private Color baseColor;
    private readonly HashSet<IHittable> hitThisTick = new();

    // What its ticks hit with, made by the weapon as it fires (ProjectileExplosive), as the shot's own attack is.
    public Attack CreateAttack(WeaponModule weapon) =>
        Attack.ForTicks(hitterStats.ResolvedUnder(weapon.Modifiers.WithoutHitBonuses()), weapon);

    // How long it lasts when this weapon leaves it, fixed as the weapon fires, like its attack.
    public float DurationFrom(WeaponModule weapon) => weapon.Resolve(StatType.Duration, duration);

    // attack: from CreateAttack; the zone keeps its own copy. duration: from DurationFrom.
    public void Initialize(Attack attack, float duration, float blastRadius, int detectLayer)
    {
        this.attack = attack.Copy();
        this.duration = duration;
        radius = blastRadius * radiusOfBlast;
        // The shot's detect layer is two above the layer of the ships it hits, as for explosions.
        targetMask = 1 << (detectLayer - 2);
        transform.localScale = Vector3.one * radius * 2f;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        baseColor = spriteRenderer.color;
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

    // A target can have several colliders on its layer: each is hit once per tick.
    private void Tick()
    {
        hitThisTick.Clear();
        foreach (var collider in Physics2D.OverlapCircleAll(transform.position, radius, targetMask))
        {
            var target = collider.GetComponent<IHittable>();
            if (target != null && !target.IsDead && hitThisTick.Add(target))
                attack.ReportHit(target, target.TakeHit(attack));
        }
    }
}
