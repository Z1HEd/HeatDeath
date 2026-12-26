using UnityEngine;

// Shock Field: a blast around the ship that reaches the weapon's range and hits everything in it (its prefab's on-hit
// effects stop and slow them).
public class ShockFieldModule : TeslaModule
{
    [Header("Shock Field")]
    [SerializeField] private Explosion blastPrefab;

    // Around the ship, fired from there, sized so the blast's edge reaches the weapon's range.
    protected override void Strike(IHittable target, Attack attack)
    {
        if (blastPrefab == null)
            return;

        float prefabRadius = blastPrefab.GetComponent<CircleCollider2D>().radius;
        Explosion blast = Instantiate(blastPrefab, transform.position, Quaternion.identity);
        blast.Initialize(attack.FiredAt(transform.position), range / prefabRadius, DetectLayer);
    }
}
