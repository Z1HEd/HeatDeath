using UnityEngine;

// After a hit, a chance to bounce on to the closest enemy in reach that the projectile hasn't hit, without using up a
// pierce. Each bounce rolls again. The chance is the gun's, 0 without an upgrade.
public class ProjectileRicochet : ProjectileComponent
{
    private float chance;
    private float range;

    public override void OnLaunched(ProjectileModule gun)
    {
        chance = gun.RicochetChance / 100f;
        range = gun.RicochetRange;
    }

    public override void AfterHit(IHittable target)
    {
        if (Random.value >= chance)
            return;

        Rigidbody2D body = projectile.Body;
        foreach (IHittable next in RangeDetector.HittablesAround(body.position, range, 1 << (gameObject.layer - 2)))
        {
            if (projectile.HasHit(next) || !next.IsTargetable)
                continue;

            projectile.Attack.Bounce(body.position);
            projectile.AddPierce();
            Vector2 direction = ((Vector2)next.transform.position - body.position).normalized;
            body.linearVelocity = direction * body.linearVelocity.magnitude;
            return;
        }
    }
}
