using System.Linq;
using UnityEngine;

// A beam that draws the enemies near it toward its centre line while it burns (Void Pull). The pull is the weapon's
// knockback, 0 without the upgrade, so heavy ships and purple shields resist it like any push.
[RequireComponent(typeof(LaserProjectile), typeof(BoxCollider2D))]
public class ProjectileBeamPull : ProjectileComponent
{
    [Tooltip("How far from the beam's centre line it reaches.")]
    [SerializeField, Min(0f)] private float reach = 1.5f;
    [Tooltip("The pull is at full strength from this far out, and falls to nothing at the centre line, so ships " +
             "settle in the beam instead of swinging through it.")]
    [SerializeField, Min(0.01f)] private float fullFrom = 1f;

    private LaserProjectile beam;
    private BoxCollider2D hitbox;

    protected override void Awake()
    {
        base.Awake();
        beam = GetComponent<LaserProjectile>();
        hitbox = GetComponent<BoxCollider2D>();
    }

    private void FixedUpdate()
    {
        if (!beam.IsBurning || beam.Attack.Stats.Knockback == 0f)
            return;
        // The beam's detect layer is two above the layer of the ships it hits, as for explosions. Each ship once,
        // however many colliders it has.
        var ships = Physics2D.OverlapBoxAll(transform.TransformPoint(hitbox.offset),
                new Vector2(reach * 2f, hitbox.size.y), transform.eulerAngles.z, 1 << (gameObject.layer - 2))
            .Select(found => found.GetComponent<Ship>()).Where(found => found != null).Distinct();
        foreach (Ship ship in ships)
            Pull(ship);
    }

    // Straight across the beam: it never drags a ship along it.
    private void Pull(Ship ship)
    {
        Vector2 across = transform.right;
        float offset = Vector2.Dot(ship.transform.position - transform.position, across);
        float share = Mathf.Clamp(offset / fullFrom, -1f, 1f);
        ship.ApplyKnockback(across * (-share * Time.fixedDeltaTime), beam.Attack.Stats.Knockback.For(beam.Attack, ship));
    }
}
