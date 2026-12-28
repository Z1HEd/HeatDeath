using UnityEngine;

// The projectile explodes where it hits or is shot down: the blast deals the damage. It may leave a hazard zone over
// the blast.
public class ProjectileExplosive : ProjectileComponent
{
    [SerializeField] private Explosion explosionPrefab;
    [Tooltip("Left where it explodes, sized by the blast. Leave empty for none.")]
    [SerializeField] private HazardZone hazardPrefab;

    // From the gun, as fired. No hazard attack without a zone.
    private float blastDiameter;
    private Attack hazardAttack;
    private float hazardDuration;

    public override void OnLaunched(ProjectileModule gun)
    {
        blastDiameter = gun.BlastDiameter;
        if (hazardPrefab == null)
            return;
        hazardAttack = hazardPrefab.CreateAttack(gun);
        hazardDuration = hazardPrefab.DurationFrom(gun);
    }

    public override void OnHit(IHittable target)
    {
        // A shot it runs into (Flak) would fly on out of the growing blast.
        if (target is ProjectileDestructible)
            target.TakeHit(projectile.Attack);
        Explode();
    }

    public override void OnEndedEarly(Vector2 from) => Explode();

    private void Explode()
    {
        Explosion explosion = Instantiate(explosionPrefab, transform.position, transform.rotation);
        explosion.Initialize(projectile.Attack, blastDiameter, gameObject.layer);
        if (hazardAttack != null)
            Instantiate(hazardPrefab, transform.position, Quaternion.identity)
                .Initialize(hazardAttack, hazardDuration, explosion.BlastRadius, gameObject.layer);
    }
}
