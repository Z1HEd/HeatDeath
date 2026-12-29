using System.Collections.Generic;
using UnityEngine;

// A beam that burns every enemy inside it while it lasts: once as the enemy touches it, then again every burn interval
// while it stays in, so an enemy held in the beam takes far more than one it sweeps over. Its weapon pierces without
// limit (-1). Its width, how long it burns, and how often come from its gun (LaserModule). It stays on the gun that
// fired it, at its angle in the gun's fan (Prism), so it sweeps as the ship moves (user, F2: "i would still bind laser
// to the ship"). When the gun fires again while it still shows, it carries on instead of being replaced (Continue).
// A stun or jam on the gun cuts it.
public class LaserProjectile : Projectile
{
    [Tooltip("Seconds the beam takes to grow to full width.")]
    [SerializeField] private float expandTime = 0.08f;
    [Tooltip("Seconds it takes to narrow and dim once it stops burning.")]
    [SerializeField] private float fadeTime = 0.15f;
    [SerializeField] private Color baseColor = new Color(1f,1f,1f);

    // Room the look draws past the beam on each side, on its material (the Void Beam's glow and embers): the sprite is
    // that much wider than the hitbox, and the shader takes the beam's width from the sprite's size.
    private static readonly int MarginId = Shader.PropertyToID("_Margin");

    private LaserModule laser;
    private float margin;
    private float age;
    // Its age when it stops burning; it fades out after that.
    private float burnEnd;
    // The same moment in game time. An enemy held in it from the start is burned duration / burn interval times
    // (at 0, 0.2, ... 0.8 s in a 1 s beam), never once more right at the end.
    private float burnsUntil;
    private Transform beam;
    private float width;
    private float burnInterval;
    // When each enemy the beam has burned is next due, if it's still inside.
    private readonly Dictionary<IHittable, float> nextBurn = new();

    // The gun it stays on, and its angle off the gun's aim.
    private Transform gun;
    private Transform firePoint;
    private float angleOffAim;

    // The beam doesn't move on its own: it points along the shot's direction, whatever the module's projectile speed.
    public override void Initialize(Vector2 direction, float speed, ProjectileModule sourceModule, Attack attack)
    {
        base.Initialize(direction, 0f, sourceModule, attack);
        laser = (LaserModule)sourceModule;
        // Burns need the trigger checked every step, even over enemies holding still.
        Body.sleepMode = RigidbodySleepMode2D.NeverSleep;

        gun = laser.transform;
        firePoint = laser.FirePoint;
        angleOffAim = Vector2.SignedAngle(Aim(), direction);
        transform.up = direction;

        beam = spriteRenderer.transform;
        Material look = spriteRenderer.sharedMaterial;
        margin = look != null && look.HasFloat(MarginId) ? look.GetFloat(MarginId) : 0f;
        ReadGun();
        UpdateBeam();
    }

    // The gun fired again while this beam still shows (it outlasts the reload): the beam stays on for another beam's
    // duration, burning in the same rhythm with the gun's numbers as they are now (width) and the new volley's attack.
    public void Continue(Attack attack)
    {
        Attack = attack;
        ReadGun();

        // Line Burn counts the enemies burned in this volley: those still inside carry over.
        var gone = new List<IHittable>();
        foreach (KeyValuePair<IHittable, float> burn in nextBurn)
            if (burn.Key.IsDead || burn.Value < Time.time - burnInterval)
                gone.Add(burn.Key);
        foreach (IHittable target in gone)
            nextBurn.Remove(target);
    }

    public bool IsBurning => !IsDead && Time.time < burnsUntil;

    // Ends the beam early: it stops burning and fades out.
    public void End()
    {
        burnsUntil = Mathf.Min(burnsUntil, Time.time);
        burnEnd = Mathf.Min(burnEnd, age);
    }

    // How wide it is, how often it burns, and how long it burns from now: the gun's numbers as they are now.
    private void ReadGun()
    {
        burnEnd = age + laser.BeamDuration;
        burnsUntil = Time.time + laser.BeamDuration - 0.001f;
        burnInterval = laser.HitInterval;
        width = laser.BeamWidth;
        var hitbox = GetComponent<BoxCollider2D>();
        hitbox.size = new Vector2(width, hitbox.size.y);
    }

    // Where the gun points: from the gun toward its fire point.
    private Vector2 Aim() => firePoint.position - gun.position;

    protected override void OnTriggerEnter2D(Collider2D collision) => TryBurn(collision);

    private void OnTriggerStay2D(Collider2D collision) => TryBurn(collision);

    // Burns an enemy inside the beam once it's due: at once if this volley hasn't burned it, then every burn interval.
    // Physics calls this once per collider, so a ship with several colliders is still burned once each time.
    private void TryBurn(Collider2D collision)
    {
        if (!IsBurning)
            return;
        var target = collision.GetComponent<IHittable>();
        if (target == null || target.IsDead)
            return;
        if (nextBurn.TryGetValue(target, out float due) && Time.time < due - 0.001f)
            return;
        Strike(target);
    }

    // Line Burn counts the other enemies this beam has burned, however often it burns each.
    protected override void Strike(IHittable target)
    {
        Attack.EnemiesHit = nextBurn.ContainsKey(target) ? nextBurn.Count - 1 : nextBurn.Count;
        nextBurn[target] = Time.time + burnInterval;
        base.Strike(target);
    }

    private void Update()
    {
        if (IsDead)
            return;

        age += Time.deltaTime;
        if (age >= burnEnd + fadeTime)
        {
            IsDead = true;
            Destroy(gameObject);
            return;
        }

        // A stunned or jammed gun stops burning (user, F2: "a stun or a jam needs to cut the beam").
        if (laser != null && laser.IsStunned)
            End();

        // Once the gun is gone (its ship destroyed), the beam stays where it is for the rest of its life.
        if (firePoint != null)
            FollowGun();
        UpdateBeam();
    }

    private void FollowGun()
    {
        transform.position = firePoint.position;
        transform.up = Quaternion.AngleAxis(angleOffAim, Vector3.forward) * Aim();
    }

    // Grows to full width, holds while it burns, then narrows and dims together.
    // Only the look changes: the hitbox on the root keeps the full width.
    private void UpdateBeam()
    {
        float grown = expandTime > 0f ? Mathf.Clamp01(age / expandTime) : 1f;
        float left = Mathf.Clamp01((burnEnd + fadeTime - age) / Mathf.Max(fadeTime, 1e-4f));

        beam.localScale = new Vector3(width * Mathf.Min(grown, left) + 2f * margin, beam.localScale.y, beam.localScale.z);
        spriteRenderer.color = new Color(baseColor.r, baseColor.g, baseColor.b, left);
    }
}
