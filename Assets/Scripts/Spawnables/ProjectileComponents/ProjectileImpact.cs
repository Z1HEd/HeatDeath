// Hits what the projectile runs into with its attack, pushing along its flight. Explosive projectiles go without it:
// their blast does the damage.
public class ProjectileImpact : ProjectileComponent
{
    public override void OnHit(IHittable target)
    {
        Attack attack = projectile.Attack;
        attack.From = transform.position;
        // A laser has no velocity, and no knockback either.
        DamageTaken taken = target.TakeHit(attack, projectile.Body.linearVelocity.normalized);
        attack.ReportHit(target, taken);
        attack.EnemiesHit++;
    }
}
