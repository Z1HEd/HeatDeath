using System.Collections.Generic;
using UnityEngine;

// An orb of Ball Lightning: flies straight, striking the targets around it every interval, and crawls while any enemy
// is within its reach. It grows from nothing to its full reach right after it's launched. Everything it strikes with
// is fixed when it's launched, so it keeps going after its weapon is gone (evolved away, its ship destroyed; user).
// It's one attack for its whole flight, which remembers the enemies it struck, as a laser beam does. Its knockback
// (Magnetic Orb) reaches every enemy within its reach at each strike, struck or not. It ends when it leaves the play
// area, or when its time runs out (in test scenes, which have no play area).
public class BallLightningOrb : MonoBehaviour
{
    // How far past the play area's edge it may go before it ends, in world units.
    private const float EdgeMargin = 1f;
    // The look's margin past the strike reach, on its material: the shader takes the reach from the sprite's size.
    private static readonly int MarginId = Shader.PropertyToID("_Margin");
    // Each orb's own random seed for its look, so orbs on screen don't flicker in step.
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    [Tooltip("Seconds it takes to grow to its full reach after launch. Its strikes reach as far as it has grown.")]
    [SerializeField, Min(0f)] private float growTime = 0.2f;

    private Attack attack;
    private readonly HashSet<IHittable> struck = new();
    private TeslaModule.BoltLook look;
    private int targetMask;
    private Vector2 direction;
    private float speed, strikingSpeedShare, timeLeft, strikeInterval, radius, margin, age, shove;
    private int targets;
    private float nextStrike;

    public void Launch(Attack attack, TeslaModule.BoltLook look, int targetMask, Vector2 direction, float speed,
        float strikingSpeedShare, float lifetime, float strikeInterval, int targets, float radius, float shove)
    {
        this.shove = shove;
        this.attack = attack;
        this.look = look;
        this.targetMask = targetMask;
        this.direction = direction;
        this.speed = speed;
        this.strikingSpeedShare = strikingSpeedShare;
        timeLeft = lifetime;
        this.strikeInterval = strikeInterval;
        this.targets = targets;
        this.radius = radius;
        var sprite = GetComponent<SpriteRenderer>();
        Material material = sprite.sharedMaterial;
        margin = material != null && material.HasFloat(MarginId) ? material.GetFloat(MarginId) : 0f;
        var block = new MaterialPropertyBlock();
        sprite.GetPropertyBlock(block);
        block.SetFloat(SeedId, Random.Range(0f, 100f));
        sprite.SetPropertyBlock(block);
        age = 0f;
        Grow();
        // The first strike as soon as it's out.
        nextStrike = 0f;
    }

    private void Update()
    {
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f || OutsidePlayArea())
        {
            Destroy(gameObject);
            return;
        }

        age += Time.deltaTime;
        float reach = Grow();

        nextStrike -= Time.deltaTime;
        if (nextStrike <= 0f)
        {
            nextStrike = strikeInterval;
            Strike(reach);
        }

        // Crawls while any enemy is within reach, and speeds up the moment none is.
        bool enemyNear = Physics2D.OverlapCircle(transform.position, reach, targetMask) != null;
        float currentSpeed = enemyNear ? speed * strikingSpeedShare : speed;
        transform.position += (Vector3)(direction * (currentSpeed * Time.deltaTime));
    }

    // Bolts to up to that many of the targets found within the reach, closest first. Hits are reported to the weapon
    // while it's there. The targets past that many still feel its knockback.
    private void Strike(float reach)
    {
        Vector2 at = transform.position;
        // Each bolt comes from where the orb is now. Its distance counts from the launch, as the orb flew there.
        attack.From = at;
        List<IHittable> found = RangeDetector.HittablesAround(at, reach, targetMask);
        for (int i = 0; i < found.Count; i++)
        {
            IHittable target = found[i];
            // Knockback pulls toward the orb's centre, in full at the edge of its reach, and shoves along its flight.
            Vector2 toCentre = Vector2.ClampMagnitude((at - (Vector2)target.transform.position) / Mathf.Max(reach, 0.01f), 1f);
            Vector2 push = toCentre + direction * shove;
            if (i >= targets)
            {
                if (target is Ship ship)
                    ship.ApplyKnockback(push, attack.Stats.Knockback.For(attack, ship));
                continue;
            }

            look.Show(transform, target);
            // The other enemies this orb struck so far count for multi-hit bonuses (Surge).
            attack.EnemiesHit = struck.Contains(target) ? struck.Count - 1 : struck.Count;
            DamageTaken taken = target.TakeHit(attack, push);
            attack.ReportHit(target, taken);
            struck.Add(target);
        }
    }

    // Its reach so far, easing out to the full reach over the grow time, and its sprite sized to match. The scale is the
    // look's only size: the shader draws the reach at half the sprite minus its margin. The orb's parts keep their size
    // whatever the reach.
    private float Grow()
    {
        float grown = growTime > 0f ? Mathf.Clamp01(age / growTime) : 1f;
        float reach = radius * (1f - (1f - grown) * (1f - grown));
        transform.localScale = Vector3.one * (2f * (reach + margin));
        return reach;
    }

    private bool OutsidePlayArea()
    {
        if (ShipBounds.Instance == null)
            return false;
        Rect area = ShipBounds.Instance.Area;
        Vector2 at = transform.position;
        return at.x < area.xMin - EdgeMargin || at.x > area.xMax + EdgeMargin
            || at.y < area.yMin - EdgeMargin || at.y > area.yMax + EdgeMargin;
    }
}
