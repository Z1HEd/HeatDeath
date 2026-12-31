using System;
using UnityEngine;
using System.Collections.Generic;

public class Explosion : MonoBehaviour
{
    // Each target it hits, after the hit (Chain Field flings a chain to each).
    public event Action<IHittable> OnHit;

    [Tooltip("Screen shake for a base missile's blast (radius 1.25). Bigger blasts shake harder and longer, in " +
             "proportion. 0: no shake.")]
    [SerializeField] private float shakeScreenDuration = 0.25f;
    [Tooltip("Screen shake for a base missile's blast (radius 1.25). Bigger blasts shake harder and longer, in proportion.")]
    [SerializeField] private float shakeStrength = 0.1f;
    private const float ShakeReferenceRadius = 1.25f;
    // Its own copy of the attack of whatever exploded (a missile, a mine, an ability), so distance counts from where it
    // was fired, and the blasts of one mine count their hits apart.
    private Attack attack;

    [Tooltip("The blast grows for this long and hits what it reaches meanwhile, then fades. Shaders without _Grows " +
             "have 0.2 written in.")]
    [SerializeField, Min(0.01f)] private float expansionDuration = 0.2f;
    [Tooltip("Knockback falls from full at the centre to this share at the edge of the blast. 1: every target alike " +
             "(Shock Field's push and pull).")]
    [SerializeField, Range(0f, 1f)] private float edgePush = 0.5f;
    [SerializeField] private float fadeDuration = 0.3f;
    [Tooltip("Its look stays for as long as the longest effect it puts on what it hits, instead of Fade Duration: Cease " +
             "Fire's static, while the guns are jammed.")]
    [SerializeField] private bool lastsWithEffects;

    private float timer;
    private float targetScale;
    private LayerMask hitLayers;

    private bool expanding = true;

    private SpriteRenderer spriteRenderer;
    private CircleCollider2D circleCollider;
    // For looks that are more than a fading picture (Explosion.shader): how far the blast has grown and faded, a seed,
    // so no two blasts look alike, whether it pulls (negative knockback) instead of pushing (VacuumPull.shader), and the
    // seconds it grows and fades (Interference.shader).
    private static readonly int GrownId = Shader.PropertyToID("_Grown"), FadedId = Shader.PropertyToID("_Faded"),
        SeedId = Shader.PropertyToID("_Seed"), PullsId = Shader.PropertyToID("_Pulls"),
        GrowsId = Shader.PropertyToID("_Grows"), FadesId = Shader.PropertyToID("_Fades");
    private MaterialPropertyBlock look;

    private readonly HashSet<IHittable> struck = new();

    // scale: the prefab's size when fully grown. Blast prefabs have a collider radius of 0.5, so it's the diameter.
    // The blast hits from its centre, at the attack's share of the damage.
    public void Initialize(Attack attack, float scale, int detectLayer)
    {
        this.attack = attack.Copy();
        this.attack.From = transform.position;
        this.attack.EnemiesHit = 0;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        circleCollider = GetComponent<CircleCollider2D>();
        look = new MaterialPropertyBlock();
        spriteRenderer.GetPropertyBlock(look);
        look.SetFloat(SeedId, UnityEngine.Random.value);
        look.SetFloat(PullsId, attack.Stats.Knockback < 0f ? 1f : 0f);
        if (lastsWithEffects && attack.Effects.LongestDuration > 0f)
            fadeDuration = attack.Effects.LongestDuration;
        look.SetFloat(GrowsId, expansionDuration);
        look.SetFloat(FadesId, fadeDuration);

        targetScale = scale;
        // The ships its layer detects, and with Flak their shots.
        hitLayers = 1 << (detectLayer - 2);
        if (attack.HitsShots)
            hitLayers |= Projectile.OpposingShots(detectLayer);
        circleCollider.includeLayers = hitLayers;

        struck.Clear();

        transform.localScale = Vector3.zero;

        timer = 0f;
        expanding = true;

        circleCollider.enabled = true;
        // A blast without shake (the EMP, Shock Field) mustn't strengthen a shake that's already running.
        float shakeScale = BlastRadius / ShakeReferenceRadius;
        if (shakeScreenDuration > 0f && ScreenShaker.Instance != null)
            ScreenShaker.Instance.Shake(shakeScreenDuration * shakeScale, shakeStrength * shakeScale);
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (expanding)
        {
            float t = Mathf.Clamp01(timer / expansionDuration);

            transform.localScale = Vector3.one * Mathf.Lerp(0f, targetScale, t);
            ShowLook(t, 0f);

            // Fully visible during damage phase
            var c = spriteRenderer.color;
            spriteRenderer.color = new Color(c.r, c.g, c.b, 1f);

            if (t >= 1f)
            {
                expanding = false;
                timer = 0f;

                // stop all damage interactions
                circleCollider.enabled = false;
            }
        }
        else
        {
            float t = Mathf.Clamp01(timer / fadeDuration);

            transform.localScale = Vector3.one * targetScale;
            ShowLook(1f, t);

            var c = spriteRenderer.color;
            spriteRenderer.color = new Color(c.r, c.g, c.b, 1f - t);

            if (t >= 1f)
                Destroy(gameObject);
        }
    }

    private void ShowLook(float grown, float faded)
    {
        look.SetFloat(GrownId, grown);
        look.SetFloat(FadedId, faded);
        spriteRenderer.SetPropertyBlock(look);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!expanding)
            return;

        if ((hitLayers & (1 << other.gameObject.layer)) == 0)
            return;

        var target = other.GetComponent<IHittable>();
        if (target == null || target.IsDead || !struck.Add(target))
            return;

        DamageTaken taken = target.TakeHit(attack, PushOn(target));
        attack.ReportHit(target, taken);
        attack.EnemiesHit++;
        OnHit?.Invoke(target);
    }

    // The blast's full radius in world units, once Initialize has run.
    public float BlastRadius => circleCollider.radius * targetScale;

    // Away from the centre (toward it for negative knockback): full knockback at the centre, edgePush of it at the
    // blast's full radius. A blast at a share of the damage pushes as much less (Chain Reaction's second blasts).
    private Vector2 PushOn(IHittable target)
    {
        Vector2 offset = target.transform.position - transform.position;
        float blastRadius = BlastRadius;
        float towardEdge = blastRadius > 0f ? Mathf.Clamp01(offset.magnitude / blastRadius) : 1f;
        return offset.normalized * (Mathf.Lerp(1f, edgePush, towardEdge) * attack.DamageScale);
    }
}