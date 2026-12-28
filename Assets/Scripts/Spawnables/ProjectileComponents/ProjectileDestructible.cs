using UnityEngine;

// The other side can shoot the projectile down: any hit destroys it. Projectiles without it (beams) can't be shot down.
// Only attacks that hit shots (Attack.HitsShots: Flak) reach it.
public class ProjectileDestructible : ProjectileComponent, IHittable
{
    public bool IsDead => this == null || projectile.IsDead;
    // Nothing aims at it.
    public bool IsTargetable => false;

    public DamageTaken TakeHit(Attack attack, Vector2 push = default)
    {
        projectile.EndEarly(attack.From);
        // An event of the weapon that did it, if it's still there (Heavy Flak).
        if (attack.Weapon != null)
            attack.Weapon.RecordEvent();
        return default;
    }
}
