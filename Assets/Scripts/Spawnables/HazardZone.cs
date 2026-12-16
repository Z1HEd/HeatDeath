using System.Collections.Generic;
using UnityEngine;

// A lingering area left by an explosive shot (Nuke's toxic cloud). Every 0.5 s it hits each enemy inside with a share
// of its max hull as true damage, credited to the weapon that fired. It hurts enemies only and fades out over its
// life.
// The prefab's sprite is a circle 1 unit across; the zone scales it to its radius.
public class HazardZone : MonoBehaviour
{
    [SerializeField] private float duration = 4f;
    [Tooltip("Percent of each enemy's max hull per second.")]
    [SerializeField] private float percentMaxHullPerSecond = 2f;
    [Tooltip("The zone's radius as a share of the blast that left it.")]
    [SerializeField] private float radiusOfBlast = 1f;
    [Tooltip("Seconds the cloud takes to spread from half size and thicken after the blast. Looks only: it hurts at " +
             "its full radius from the start.")]
    [SerializeField] private float spreadTime = 0.6f;

    // Credited to the attack that left it.
    private ModuleDefinition source;
    private Ship attacker;
    private float radius;
    private int targetMask;
    private float age;
    private DamageTicks ticks;
    private SpriteRenderer spriteRenderer;
    private Color baseColor;
    private readonly HashSet<IHittable> hitThisTick = new();

    public void Initialize(Attack attack, float blastRadius, int detectLayer)
    {
        source = attack.Source;
        attacker = attack.Attacker;
        radius = blastRadius * radiusOfBlast;
        // The shot's detect layer is two above the layer of the ships it hits, as for explosions.
        targetMask = 1 << (detectLayer - 2);
        transform.localScale = Vector3.one * radius * 2f;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        baseColor = spriteRenderer.color;
    }

    private void Update()
    {
        for (int due = ticks.Advance(Time.deltaTime, duration - age); due > 0; due--)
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
            if (target == null || target.IsDead || !hitThisTick.Add(target))
                continue;

            // Fired from the target's own position: no backstab, no knockback, no distance bonus.
            Vector2 at = target.transform.position;
            target.TakeHit(Attack.PercentOfMaxHull(percentMaxHullPerSecond * DamageTicks.Interval, source, attacker,
                at));
        }
    }
}
