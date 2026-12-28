using System.Collections.Generic;
using UnityEngine;

// For projectiles so fast that they'd skip over a ship between two physics steps (Particle Accelerator): hits everything
// on the way it's about to fly, in order. Unity's own continuous collision detection does nothing for triggers, which
// projectiles are.
public class ProjectileContinuousCollision : ProjectileComponent
{
    private readonly List<RaycastHit2D> hits = new();
    private Collider2D hitbox;
    private ContactFilter2D filter;

    public override void OnLaunched(ProjectileModule gun)
    {
        hitbox = GetComponent<Collider2D>();
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
    }

    private void FixedUpdate()
    {
        if (projectile.IsDead)
            return;

        Vector2 velocity = projectile.Body.linearVelocity;
        Vector3 start = transform.position;
        hitbox.Cast(velocity, filter, hits, velocity.magnitude * Time.fixedDeltaTime);
        foreach (RaycastHit2D hit in hits)
        {
            // Each hit lands where the two touch, so its sparks show there.
            transform.position = start + (Vector3)velocity.normalized * hit.distance;
            projectile.Meet(hit.collider);
            if (projectile.IsDead)
                return;
        }
        transform.position = start;
    }
}
