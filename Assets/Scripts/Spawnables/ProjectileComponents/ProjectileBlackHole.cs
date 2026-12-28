using UnityEngine;

// The projectile opens a black hole where it hits or is shot down, instead of exploding: the hole pulls and goes off at
// the end, and a hazard zone in its middle does the crushing meanwhile.
public class ProjectileBlackHole : ProjectileComponent
{
    [SerializeField] private BlackHole holePrefab;
    [Tooltip("Hurts the enemies in the hole's disc for as long as the hole is open. The hole is drawn over it, so its " +
             "own picture is off.")]
    [SerializeField] private HazardZone crushPrefab;

    // From the gun, as fired.
    private float blastDiameter, duration;
    private Attack crush;

    public override void OnLaunched(ProjectileModule gun)
    {
        blastDiameter = gun.BlastDiameter;
        duration = crushPrefab.DurationFrom(gun);
        crush = crushPrefab.CreateAttack(gun);
    }

    public override void OnHit(IHittable target)
    {
        // A shot it runs into (Flak) would fly on out of the hole.
        if (target is ProjectileDestructible)
            target.TakeHit(projectile.Attack);
        Open();
    }

    public override void OnEndedEarly(Vector2 from) => Open();

    private void Open()
    {
        Instantiate(holePrefab, transform.position, Quaternion.identity)
            .Initialize(projectile.Attack, duration, blastDiameter, gameObject.layer);
        Instantiate(crushPrefab, transform.position, Quaternion.identity)
            .Initialize(crush, duration, blastDiameter / 2f, gameObject.layer);
    }
}
