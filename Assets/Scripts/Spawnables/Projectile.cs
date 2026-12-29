using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// A shot: it flies straight, carries its weapon's attack, and ends on the hit after its last pierce. What its hits do
// and where it goes next is up to the components on its prefab (ProjectileComponent).
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    // The attack it carries, fired with it. Its on-hit effects are rolled again on every hit.
    public Attack Attack { get; protected set; }
    public Rigidbody2D Body { get; private set; }
    public bool IsDead { get; protected set; }
    // The enemy a component steers it to, if one does: the only one it may hit a second time (Double Strike on an enemy
    // alone).
    public IHittable Target { get; set; }

    protected SpriteRenderer spriteRenderer;
    private ProjectileComponent[] components;
    private float piercesLeft;
    private readonly HashSet<IHittable> struck = new HashSet<IHittable>();

    protected virtual void Awake()
    {
        Body = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        components = GetComponents<ProjectileComponent>();
    }

    // Direction apart from speed, so a projectile with speed 0 (a laser) still knows where it points.
    // The attack is this projectile's own copy of its volley's.
    public virtual void Initialize(Vector2 direction, float speed, ProjectileModule gun, Attack attack)
    {
        Body.linearVelocity = direction * speed;
        Attack = attack;
        if (Attack.HitsShots)
            GetComponent<Collider2D>().includeLayers = OpposingShots(gameObject.layer);
        piercesLeft = gun.Piercing < 0f ? float.PositiveInfinity : Mathf.Floor(gun.Piercing);

        foreach (ProjectileComponent component in components)
            component.OnLaunched(gun);
    }

    // The other side's shots, for a collider on this layer: the collision matrix keeps the two apart.
    public static LayerMask OpposingShots(int ownLayer) =>
        LayerMask.GetMask(ownLayer == LayerMask.NameToLayer("DetectEnemy") ? "DetectPlayer" : "DetectEnemy");

    protected virtual void OnTriggerEnter2D(Collider2D collision) => Meet(collision);

    // It ran into this: a hit, if that's a target it can hit.
    public void Meet(Collider2D other)
    {
        if (IsDead)
            return;
        var target = other.GetComponent<IHittable>();
        if (target == null || target.IsDead || !CanHit(target))
            return;

        struck.Add(target);
        Strike(target);
        if (piercesLeft > 0f)
            piercesLeft--;
        else
            Kill();
    }

    public bool HasHit(IHittable target) => struck.Contains(target);
    protected virtual bool CanHit(IHittable target) => !HasHit(target) || target == Target;

    protected virtual void Strike(IHittable target)
    {
        foreach (ProjectileComponent component in components)
            component.OnHit(target);
        foreach (ProjectileComponent component in components)
            component.AfterHit(target);
    }

    // During a hit, this keeps it from spending a pierce (Ricochet).
    public void AddPierce() => piercesLeft++;

    // Ends it before it hits anything: shot down from there, or one mine too many.
    public void EndEarly(Vector2 from)
    {
        if (IsDead)
            return;
        foreach (ProjectileComponent component in components)
            component.OnEndedEarly(from);
        Kill();
    }

    // Stops and hides it, and removes it once its trail and effects have faded.
    public void Kill()
    {
        if (IsDead)
            return;

        IsDead = true;
        Body.linearVelocity = Vector2.zero;
        spriteRenderer.enabled = false;
        StartCoroutine(DestroyAfterFade());
    }

    private IEnumerator DestroyAfterFade()
    {
        yield return new WaitForSeconds(0.2f);
        Destroy(gameObject);
    }
}
