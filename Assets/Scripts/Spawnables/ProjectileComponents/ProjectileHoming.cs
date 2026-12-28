using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Turns the projectile toward an enemy within its gun's seeking range. It holds one target, ranked by the gun's target
// priorities, like the gun itself.
public class ProjectileHoming : ProjectileComponent
{
    [Tooltip("Seconds it flies straight before it starts to turn.")]
    [SerializeField, Min(0f)] private float lockDelay = 0.5f;
    [Tooltip("Degrees per second.")]
    [SerializeField, Min(0f)] private float turnSpeed = 120f;

    private static readonly List<ProjectileHoming> flying = new();

    private RangeDetector detector;
    private List<TargetPriority> priorities;
    private ProjectileRoute route;
    private float lockTime;

    // How many homing projectiles go after this target (FewestShotsAfter).
    public static int ShotsAfter(IHittable target) => flying.Count(homing => homing.projectile.Target == target);

    private void OnEnable() => flying.Add(this);
    private void OnDisable() => flying.Remove(this);

    public override void OnLaunched(ProjectileModule gun)
    {
        detector = RangeDetector.FindOrCreate(transform);
        detector.gameObject.layer = gameObject.layer;
        detector.Initialize(gun.SeekingRange);

        priorities = new List<TargetPriority> { new NotHitYet(projectile) };
        priorities.AddRange(gun.TargetPriorities);
        route = gun.Route;
        if (route != null)
            turnSpeed *= route.TurnFactor;
        lockTime = Time.time + lockDelay;
        transform.up = projectile.Body.linearVelocity;
    }

    private void FixedUpdate()
    {
        if (projectile.IsDead)
            enabled = false;
        else if (Time.time >= lockTime)
            Steer(turnSpeed * Time.fixedDeltaTime);
    }

    // It may survive the hit (Double Strike): at once toward its next target, as a ricochet turns.
    public override void AfterHit(IHittable target)
    {
        projectile.Attack.Bounce(projectile.Body.position);
        Steer(180f);
    }

    private void Steer(float maxTurn)
    {
        IHittable target = projectile.Target = detector.Pick(projectile.Target, priorities);
        if (target == null)
            return;

        Rigidbody2D body = projectile.Body;
        Vector2 aim = target.transform.position;
        if (route != null)
        {
            float turnRadius = body.linearVelocity.magnitude / (Mathf.Max(turnSpeed, 1f) * Mathf.Deg2Rad);
            aim = route.AimPoint(aim, body.position, body.linearVelocity, turnRadius);
        }

        float angle = Vector2.SignedAngle(body.linearVelocity, aim - body.position);
        body.linearVelocity = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxTurn, maxTurn)) * body.linearVelocity;
        transform.up = body.linearVelocity;
    }

    // Enemies it hasn't hit first, so one that survives its hit (Double Strike) goes on to the next, and comes back for
    // the same one when it's alone.
    private class NotHitYet : TargetPriority
    {
        private readonly Projectile projectile;
        public NotHitYet(Projectile projectile) => this.projectile = projectile;
        public override bool Retarget => true;
        public override float Score(IHittable target, Vector2 from) => projectile.HasHit(target) ? 0f : 1f;
    }
}
