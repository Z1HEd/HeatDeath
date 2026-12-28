using UnityEngine;

// Electric projectiles: lightning over the hull of each enemy they hit, as after a Tesla strike.
public class ProjectileShock : ProjectileComponent
{
    [SerializeField] private Material material;
    [SerializeField, Min(0f)] private float duration = 0.2f;
    [Tooltip("How often the strands re-roll, in seconds.")]
    [SerializeField, Min(0.01f)] private float jitter = 0.03f;

    public override void AfterHit(IHittable target)
    {
        if (target.IsDead)
            return;
        var sprite = GetComponentInChildren<SpriteRenderer>();
        ShipLightningOverlay.Spawn(target.transform, duration, jitter, material,
            sprite.sortingLayerID, sprite.sortingOrder - 1);
    }
}
