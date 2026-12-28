using UnityEngine;

// One thing a projectile does: its damage, a blast, homing, sparks. The projectile tells all the components on its
// prefab what happens to it and knows none of them. A component overrides only the moments it needs, and it mustn't
// depend on their order.
[RequireComponent(typeof(Projectile))]
public abstract class ProjectileComponent : MonoBehaviour
{
    protected Projectile projectile;

    protected virtual void Awake() => projectile = GetComponent<Projectile>();

    // As it's fired: the component takes the numbers it needs from the gun.
    public virtual void OnLaunched(ProjectileModule gun) {}

    // It hit this target: what the hit does.
    public virtual void OnHit(IHittable target) {}

    // Every component's OnHit is done: where it flies next, and anything that depends on what the hit did.
    public virtual void AfterHit(IHittable target) {}

    // It ended before it hit anything (Projectile.EndEarly).
    public virtual void OnEndedEarly(Vector2 from) {}
}
