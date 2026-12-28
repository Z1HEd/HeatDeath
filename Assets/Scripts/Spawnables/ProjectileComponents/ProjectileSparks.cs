using UnityEngine;

// Sparks where the projectile hits or is shot down.
public class ProjectileSparks : ProjectileComponent
{
    [SerializeField] private GameObject sparksPrefab;
    [Tooltip("0: the sparks fly on the way the projectile was going. 1: straight off what it hit.")]
    [SerializeField, Range(0f, 1f)] private float normalBias = 0.3f;

    public override void OnHit(IHittable target) => Spawn(target.transform.position);
    public override void OnEndedEarly(Vector2 from) => Spawn(from);

    private void Spawn(Vector2 stoppedBy)
    {
        Vector2 flight = projectile.Body.linearVelocity.normalized;
        Vector2 normal = ((Vector2)transform.position - stoppedBy).normalized;
        GameObject sparks = Instantiate(sparksPrefab, transform.position, Quaternion.identity);
        sparks.transform.right = Vector2.Lerp(flight, normal, normalBias);
    }
}
