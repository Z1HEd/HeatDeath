using UnityEngine;

// Shock Field: a blast around the ship that reaches the weapon's range and hits everything in it. Chain targets
// beyond the first add more blasts, each weaker. Only the first applies on-hit effects, so they add damage, not stun.
public class ShockFieldModule : TeslaModule
{
    [Header("Shock Field")]
    [SerializeField] private Explosion blastPrefab;
    [Tooltip("Seconds between the pulses of one strike.")]
    [SerializeField] private float pulseInterval = 0.3f;

    protected override void Strike(IHittable target, Attack attack)
    {
        if (blastPrefab == null)
            return;

        StartCoroutine(RepeatStrikes(attack, pulseInterval, (pulse, each) =>
        {
            Blast(pulse == 0 ? each : each.WithoutEffects());
            return true;
        }));
    }

    // Around the ship wherever it is by then, fired from there, sized so the blast's edge reaches the weapon's range.
    private void Blast(Attack attack)
    {
        float prefabRadius = blastPrefab.GetComponent<CircleCollider2D>().radius;
        Explosion blast = Instantiate(blastPrefab, transform.position, Quaternion.identity);
        blast.Initialize(attack.FiredAt(transform.position), range / prefabRadius, DetectLayer);
    }
}
