using UnityEngine;

// On a StatusVisual prefab: while it's on a ship, its thrusters pour out plain grey smoke instead of fire: clouds that
// billow out, darken, and thin away over their longer life (see ThrusterStyle).
public class ThrusterSmoke : ThrusterStyle
{
    [Tooltip("The smoke's colour as it leaves the engine; alpha is how see-through it starts.")]
    [SerializeField] private Color color = new Color(0.5f, 0.5f, 0.52f, 0.75f);
    [Tooltip("The colour it darkens to by the end of its life, while it fades out.")]
    [SerializeField] private Color endColor = new Color(0.18f, 0.18f, 0.2f);
    [Tooltip("Start size relative to the fire's.")]
    [SerializeField] private float sizeMultiplier = 1.2f;
    [Tooltip("How many times its start size each cloud grows to by the end of its life.")]
    [SerializeField] private float growth = 2.5f;
    [SerializeField] private float lifetimeMultiplier = 2f;

    public override void Apply(ParticleSystem thruster)
    {
        var main = thruster.main;
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white);
        main.startSizeMultiplier *= sizeMultiplier;
        main.startLifetimeMultiplier *= lifetimeMultiplier;

        var overLifetime = thruster.colorOverLifetime;
        overLifetime.enabled = true;
        overLifetime.color = new ParticleSystem.MinMaxGradient(Darkening());

        // Grows from its start size to growth times it; the curve stays within 0-1 and the multiplier scales it.
        var sizeOverLifetime = thruster.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.separateAxes = false;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(growth, AnimationCurve.Linear(0f, 1f / growth, 1f, 1f));
    }

    // From the smoke's colour to the darker end colour, thinning out to nothing by the end of each cloud's life.
    private Gradient Darkening()
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(endColor, 1f) },
                         new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(color.a * 0.5f, 0.5f),
                                 new GradientAlphaKey(0f, 1f) });
        return gradient;
    }
}
