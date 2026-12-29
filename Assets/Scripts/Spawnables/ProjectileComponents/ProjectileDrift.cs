using System.Collections.Generic;
using UnityEngine;

// Once it has landed, the projectile drifts toward an enemy within its gun's seeking range (Magnetic Charges on the
// Mines), picked and held as the gun picks its targets. Without a seeking range, or with no enemy in it, it stays
// where it is.
public class ProjectileDrift : ProjectileComponent
{
    [Tooltip("Units per second.")]
    [SerializeField, Min(0f)] private float speed = 2f;
    [Tooltip("Seconds after its throw that it has landed and may drift.")]
    [SerializeField, Min(0f)] private float landTime = 0.6f;

    private RangeDetector detector;
    private IReadOnlyList<TargetPriority> priorities;
    private float landedAt;
    private int enemies;

    public override void OnLaunched(ProjectileModule gun)
    {
        detector = RangeDetector.FindOrCreate(transform);
        enabled = gun.SeekingRange > 0f;
        detector.gameObject.SetActive(enabled);
        if (!enabled)
            return;

        detector.gameObject.layer = gameObject.layer;
        detector.Initialize(gun.SeekingRange);
        priorities = gun.TargetPriorities;
        landedAt = Time.time + landTime;
        enemies = Physics2D.GetLayerCollisionMask(gameObject.layer);
    }

    private void FixedUpdate()
    {
        Rigidbody2D body = projectile.Body;
        // With an enemy inside its fuse it holds still: only one that moves in sets it off (Multicharge Mines), so
        // following an enemy it touches would never set it off again.
        if (projectile.IsDead || Time.time < landedAt || body.IsTouchingLayers(enemies))
            return;

        IHittable target = projectile.Target = detector.Pick(projectile.Target, priorities);
        if (target != null)
            body.linearVelocity = ((Vector2)target.transform.position - body.position).normalized * speed;
    }
}
