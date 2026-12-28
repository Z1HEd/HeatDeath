using UnityEngine;

// A mine: any enemy that comes close sets it off, even one it has hit before. Its trigger is the fuse, its body's
// damping stops it after the throw, and its blast is a component (ProjectileExplosive).
public class MineProjectile : Projectile
{
    [Tooltip("Seconds a mine that survives its explosion ignores enemies before it can go off again.")]
    [SerializeField] private float rearmTime;
    private float armedAt;

    protected override bool CanHit(IHittable target) => Time.time >= armedAt;

    protected override void Strike(IHittable target)
    {
        armedAt = Time.time + rearmTime;
        base.Strike(target);
    }
}
