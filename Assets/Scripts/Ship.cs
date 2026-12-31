using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

[RequireComponent(typeof(ModuleManager))]
[RequireComponent(typeof(EffectManager))]
[RequireComponent(typeof(UpgradeManager))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class Ship : MonoBehaviour, IHittable
{
    private static readonly int FlashColorID =
        Shader.PropertyToID("_FlashColor");

    private static readonly int FlashAmountID =
        Shader.PropertyToID("_FlashAmount");
    public event Action OnDeath;
    // Its purple shields kept a debuff off it, with the ship that sent it (null once that one is gone).
    public event Action<Ship> OnDebuffBlocked;
    // A hit is about to land, and a listener may block it whole (Full Block, a plate).
    public event Action<IncomingHit> OnHitLanding;
    // One did: this attack's hit was cancelled.
    public event Action<Attack> OnHitBlocked;
    // It destroyed something, whose scrap isn't paid yet, so scrap bonuses that start now count for it.
    public event Action OnKill;

    [Tooltip("Pushes can raise the ship's knockback speed away from the hit up to this, in units per second.")]
    [SerializeField] private float knockbackSpeedCap = 8f;
    [SerializeField] private List<ParticleSystem> deathParticles = new List<ParticleSystem>();

    private Rigidbody2D shipRigidbody;
    private ShipCoreModule coreModule;
    private bool dead;
    // The hull's own copy of its material; the guns' copies are made from it.
    private Material hullMaterial;
    // One copy per renderer: sprites with different textures must not share a material.
    private readonly List<Material> flashMaterials = new List<Material>();
    // The running damage flash: a new hit restarts it rather than running a second one alongside.
    private Coroutine flashRoutine;
    private static readonly WaitForSeconds FlashWhiteTime = new WaitForSeconds(0.03f);
    // The damage flash now: its colour, and as alpha how much of it covers the hull and guns. For looks that draw the
    // hull again (StatusVisual).
    public Color Flash { get; private set; } = Color.clear;

    // Set by F4 on the player.
    public bool IgnoresKnockback { get; set; }
    // The part of the ship's velocity that comes from pushes. Thrusters steer only the rest, so they never cancel a
    // push: it fades with drag, like any speed the ship doesn't thrust against.
    public Vector2 KnockbackVelocity { get; private set; }
    // Purple shields are up: no on-hit effects. Knockback still pushes it (user, 2026-12-29).
    public bool BlocksControl => coreModule != null && coreModule.BlocksControl;
    // Its movement froze it in place (Anchored: Fortress, Chain Grappler's lock), so pushes don't move it.
    private bool IsAnchored => (shipRigidbody.constraints & RigidbodyConstraints2D.FreezePosition) != 0;
    // Destroyed counts too: held as an IHittable, a destroyed ship isn't == null.
    public bool IsDead => dead || this == null;
    private static int ghostLayer = -1;
    // On the Ghost layer (GhostEffect): only the play area's walls stop it, and no weapon picks it as a target.
    public bool IsGhost
    {
        get
        {
            if (ghostLayer < 0)
                ghostLayer = LayerMask.NameToLayer("Ghost");
            return gameObject.layer == ghostLayer;
        }
    }
    // Weapons pick it as a target: not a ghost, and not untargetable (Reaper's ambush).
    public bool IsTargetable => !IsGhost && (coreModule == null || !coreModule.Untargetable);
    // What hit conditions and targeting read (IHittable), from its core and effects.
    public float MaxHull => coreModule.MaxHealth;
    public float HullShare => coreModule.HealthFraction;
    public float MaxShields => coreModule.MaxShields;
    public float Shields => coreModule.ActiveShields;
    public float HullAndShieldsShare => coreModule.PoolFraction;
    public int DebuffKinds => EffectManager.DebuffKinds;
    // Events, for conditions and triggers: this ship's kills by any hit it dealt, and the hits it took, by the part
    // they damaged. The counts let a trigger fire once per event, however many land in one frame. Its kills, with their
    // ranks, and all damage it took are kept with their times for 30 s (KillsWithin, DamageWithin).
    private const float EventMemory = 30f;
    private readonly Queue<(float time, ShipRank rank)> kills = new();
    private readonly Queue<(float time, DamageTaken damage)> damageTaken = new();
    public int KillCount { get; private set; }
    public float LastKillTime { get; private set; } = float.NegativeInfinity;
    private readonly int[] hitCounts = new int[3];
    private readonly float[] lastHitTimes = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
    public int HitCount(DamagedPart part) => hitCounts[(int)part];
    public float LastHitTime(DamagedPart part) => lastHitTimes[(int)part];
    // The rams this ship dealt (clinch hits don't count), for RammedCondition, and the ship it rammed last, for
    // effects on it (RammedShipEffect): none when the last thing it rammed wasn't a ship.
    public int RamCount { get; private set; }
    public float LastRamTime { get; private set; } = float.NegativeInfinity;
    public Ship LastRammed { get; private set; }
    public ShipCoreModule CoreModule => coreModule;
    public ShipAppearance Appearance { get; private set; }
    public ModuleManager ModuleManager { get; private set; }
    public EffectManager EffectManager { get; private set; }
    public UpgradeManager UpgradeManager { get; private set; }
    // Each target this ship is in contact with after ramming it, and when its next clinch hit lands.
    private readonly Dictionary<IHittable, float> clinches = new Dictionary<IHittable, float>();
    // The prefab's name, for statistics. A plain field, so it stays readable after the ship is destroyed.
    public string Kind { get; private set; }
    // Set by the spawner from the enemy's wave entry. Every other ship is normal.
    public ShipRank Rank { get; set; }
    // When the ship appeared, in game time, for timers.
    public float SpawnTime { get; private set; }
    // Roughly half the hull's size, from its solid colliders, for keeping ships apart.
    public float HullRadius { get; private set; }

    protected virtual void Awake()
    {
        Kind = name.Replace("(Clone)", "").Trim();
        SpawnTime = Time.time;
        foreach (Collider2D hull in GetComponentsInChildren<Collider2D>())
            if (!hull.isTrigger)
                HullRadius = Mathf.Max(HullRadius, hull.bounds.extents.x, hull.bounds.extents.y);
        ModuleManager = GetComponent<ModuleManager>();
        EffectManager = GetComponent<EffectManager>();
        UpgradeManager = GetComponent<UpgradeManager>();
        shipRigidbody = GetComponent<Rigidbody2D>();
        coreModule = GetComponentInChildren<ShipCoreModule>();

        // In Awake so it exists before any weapon's Start.
        var spriteRenderer = GetComponent<SpriteRenderer>();
        hullMaterial = Instantiate(spriteRenderer.sharedMaterial);
        spriteRenderer.sharedMaterial = hullMaterial;
        flashMaterials.Add(hullMaterial);

        Appearance = new ShipAppearance(this);
    }

    protected virtual void OnDestroy()
    {
        foreach (var material in flashMaterials)
            Destroy(material);
    }

    // Makes a renderer on this ship (a gun) take part in the damage flash.
    public void AddFlashRenderer(SpriteRenderer flashRenderer)
    {
        if (hullMaterial == null)
            return;

        Material copy = Instantiate(hullMaterial);
        flashRenderer.sharedMaterial = copy;
        flashMaterials.Add(copy);
    }

    protected virtual void Update() { }

    // Drag slows the whole body, pushes included, so the knockback part fades at the same rate (the physics engine's
    // damping: v / (1 + dt × damping) per step).
    private void FixedUpdate()
    {
        if (KnockbackVelocity == Vector2.zero)
            return;

        Vector2 faded = KnockbackVelocity / (1f + Time.fixedDeltaTime * shipRigidbody.linearDamping);
        KnockbackVelocity = faded.sqrMagnitude > 0.0001f ? faded : Vector2.zero;
    }

    // One hit of an attack on this ship, pushed along push (its length scales the push). Always in this order: hit
    // block; damage; death; flash; on-hit effects; knockback. Purple shields are checked after the damage, so the hit
    // that breaks them still applies its effects.
    public DamageTaken TakeHit(Attack attack, Vector2 push = default)
    {
        if (dead || coreModule == null)
            return default;
        // A blocked hit (Backlash) is cancelled whole: no damage, effects, or push. Lingering damage goes through
        // without using a block up, and so do a delayed hit landing now and every hit while the ship takes no damage
        // anyway.
        if (!attack.Lingering && !attack.Delayed && !coreModule.Invincible && IsBlocked(attack))
        {
            OnHitBlocked?.Invoke(attack);
            return default;
        }

        // Numbing Rage sets the damage aside to land later (DelayDamageEffect). The rest of the hit still lands now.
        bool waits = EffectManager.Running<DelayDamageEffect>().Any(effect => effect.TryDelay(attack));
        DamageTaken taken = waits ? default : coreModule.ApplyDamage(attack);
        RecordDamage(taken);
        if (coreModule.CurrentHealth <= 0f)
        {
            // The attacker may be gone by now (a shot still flying, damage over time).
            if (taken.Killed && attack.Attacker != null)
                attack.Attacker.RecordKill(Rank);
            ApplyHitEffects(attack);
            Die(attack);
            return taken;
        }

        // A tick's shorter flash never cuts off one that's running.
        if ((taken.Hull > 0f || taken.ShieldsBroken) && !(attack.Lingering && flashRoutine != null))
        {
            if (flashRoutine != null)
                StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(DamageFlash(attack.Lingering));
        }
        ApplyHitEffects(attack);
        ApplyKnockback(push, attack.Stats.Knockback.For(attack, this));
        return taken;
    }

    private bool IsBlocked(Attack attack)
    {
        var hit = new IncomingHit(attack);
        OnHitLanding?.Invoke(hit);
        return hit.Blocked;
    }

    // The one record of the damage the ship took. A tick of lingering damage is remembered too, but it isn't a hit
    // (user, 2026-12-27), so it doesn't count toward hit conditions (under fire, damaged).
    private void RecordDamage(in DamageTaken taken)
    {
        if (taken.Shields + taken.Hull <= 0f)
            return;
        damageTaken.Enqueue((Time.time, taken));
        while (damageTaken.Peek().time < Time.time - EventMemory)
            damageTaken.Dequeue();

        if (taken.Lingering)
            return;
        RecordHit(DamagedPart.Any);
        if (taken.Shields > 0f)
            RecordHit(DamagedPart.Shields);
        if (taken.Hull > 0f)
            RecordHit(DamagedPart.Hull);
    }

    private void RecordHit(DamagedPart part)
    {
        hitCounts[(int)part]++;
        lastHitTimes[(int)part] = Time.time;
    }

    // Conditions that count kills count this one at once, before its scrap is paid.
    private void RecordKill(ShipRank rank)
    {
        KillCount++;
        LastKillTime = Time.time;
        kills.Enqueue((Time.time, rank));
        while (kills.Peek().time < Time.time - EventMemory)
            kills.Dequeue();
        EffectManager.RecalculateIfNeeded();
        OnKill?.Invoke();
    }

    // All damage it took in the last few seconds (up to 30) and when, the oldest first, and how many hits those were.
    public IEnumerable<(float time, DamageTaken damage)> DamageWithin(float seconds) =>
        damageTaken.Where(taken => Time.time - taken.time <= seconds);
    public int HitsWithin(float seconds) => DamageWithin(seconds).Count(taken => !taken.damage.Lingering);
    // The same for its kills: all, or those of one rank.
    public int KillsWithin(float seconds) => kills.Count(kill => Time.time - kill.time <= seconds);
    public int KillsWithin(float seconds, ShipRank rank) =>
        kills.Count(kill => kill.rank == rank && Time.time - kill.time <= seconds);

    // In contact with something it rammed. A destroyed one may still be listed until contact ends.
    public bool IsClinching
    {
        get
        {
            foreach (IHittable target in clinches.Keys)
                if (!target.IsDead)
                    return true;
            return false;
        }
    }

    // Pushes the ship along the push, at power × its length in units per second: a hit's knockback, or a push without a
    // hit (Ball Lightning on enemies its orb doesn't strike, the Black Hole's pull, a gun's recoil). Negative power
    // pulls: against the push, toward where the hit came from (Pulling Field).
    public void ApplyKnockback(Vector2 push, float power)
    {
        if (dead || IgnoresKnockback || IsAnchored || power == 0f)
            return;

        // Pushes add up, but only to the cap: the knockback speed along the push rises by the push, at most to the
        // cap, and never falls. Knockback across the push is untouched. How far a ship is pushed is up to its knockback
        // resistance alone, never its mass.
        Vector2 change = push * (power * coreModule.KnockbackTaken);
        float strength = change.magnitude;
        if (strength <= 0f)
            return;
        Vector2 direction = change / strength;
        float along = Vector2.Dot(KnockbackVelocity, direction);
        float newAlong = Mathf.Max(along, Mathf.Min(along + strength, knockbackSpeedCap));
        Vector2 added = direction * (newAlong - along);
        KnockbackVelocity += added;
        shipRigidbody.linearVelocity += added;
    }

    // Scales the ship's whole velocity, its pushes included (a stun's sudden stop).
    public void ScaleVelocity(float factor)
    {
        shipRigidbody.linearVelocity *= factor;
        KnockbackVelocity *= factor;
    }

    // Keeps the ship within radius of a point, as a round wall would: back onto the edge, and its motion outward stops,
    // pushes included (only the ship changes its pushes' share of its velocity). An anchored ship stays where it is.
    public void KeepWithin(Vector2 centre, float radius)
    {
        Vector2 offset = shipRigidbody.position - centre;
        float distance = offset.magnitude;
        if (IsAnchored || distance <= radius || distance < 0.0001f)
            return;

        Vector2 outward = offset / distance;
        shipRigidbody.position = centre + outward * radius;
        float speedOut = Vector2.Dot(shipRigidbody.linearVelocity, outward);
        if (speedOut > 0f)
            shipRigidbody.linearVelocity -= outward * speedOut;
        float pushOut = Vector2.Dot(KnockbackVelocity, outward);
        if (pushOut > 0f)
            KnockbackVelocity -= outward * pushOut;
    }

    // A ship rebuilt from another (core evolution) moves on as that one did, its pushes included.
    public void TakeOverMotion(Ship from)
    {
        shipRigidbody.linearVelocity = from.shipRigidbody.linearVelocity;
        KnockbackVelocity = from.KnockbackVelocity;
    }

    // A wall or a ship the push runs into stops that part of it, as the collision stops the body.
    private void StopKnockbackAgainst(Collision2D collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            // The normal points away from what was hit, so a push into it runs against the normal.
            Vector2 normal = collision.GetContact(i).normal;
            float into = Vector2.Dot(KnockbackVelocity, normal);
            if (into < 0f)
                KnockbackVelocity -= normal * into;
        }
    }

    // Rolled for this hit, and each ship gets its own copies: one explosion can hit several ships with the same effects.
    // A ship the hit destroyed, or whose purple shields are up, takes only the ones that always land (blasts).
    private void ApplyHitEffects(Attack attack)
    {
        if (attack.Effects == null)
            return;

        bool blocks = BlocksControl, takesAll = !blocks && coreModule.CurrentHealth > 0f;
        foreach (var effect in attack.Effects.Roll(attack, this))
            if (takesAll || effect.AlwaysLands)
                EffectManager.AddHitEffect(effect.Copy());
            else if (blocks && effect.IsDebuff)
                OnDebuffBlocked?.Invoke(attack.Attacker);
    }

    // Destroyed by this attack.
    protected virtual void Die(Attack killer)
    {
        if (dead)
            return;

        dead = true;
        OnDeath?.Invoke();
        foreach (var particle in deathParticles)
        {
            Instantiate(particle,transform.position,Quaternion.identity);
        }
        Destroy(gameObject);
    }
    // White, then a red fade. A tick of lingering damage only blinks white (user, 2026-12-28).
    private IEnumerator DamageFlash(bool isTick)
    {
        SetFlash(Color.white, 1f);

        yield return FlashWhiteTime;

        // red damage fade
        Color red = new Color(1f, 0.2f, 0.2f);

        float duration = isTick ? 0f : 0.08f;
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;

            SetFlash(red, 1f - (t / duration));

            yield return null;
        }

        SetFlash(red, 0f);
        flashRoutine = null;
    }

    private void SetFlash(Color color, float amount)
    {
        Flash = new Color(color.r, color.g, color.b, amount);
        foreach (var material in flashMaterials)
        {
            material.SetColor(FlashColorID, color);
            material.SetFloat(FlashAmountID, amount);
        }
    }


    // A ram on contact: an ordinary hit of the core's ram attack, pushing what it hits away. Its damage scales with how
    // fast the two closed in.
    private void OnCollisionEnter2D(Collision2D collision)
    {
        StopKnockbackAgainst(collision);
        if (!TryGetRamTarget(collision, out IHittable target))
            return;

        ContactPoint2D contact = collision.GetContact(0);
        float closingSpeed = Mathf.Abs(Vector2.Dot(collision.relativeVelocity, contact.normal));
        target.TakeHit(coreModule.Ram(closingSpeed), -contact.normal);
        clinches[target] = Time.time + coreModule.ClinchInterval;
        RamCount++;
        LastRamTime = Time.time;
        LastRammed = target as Ship;
    }

    // A clinch: while the two stay in contact, a weaker hit at a steady pace.
    private void OnCollisionStay2D(Collision2D collision)
    {
        StopKnockbackAgainst(collision);
        if (!TryGetRamTarget(collision, out IHittable target)
            || !clinches.TryGetValue(target, out float nextHit) || Time.time < nextHit)
            return;

        clinches[target] = nextHit + coreModule.ClinchInterval;
        target.TakeHit(coreModule.Clinch());
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        var target = collision.gameObject.GetComponent<IHittable>();
        if (target != null)
            clinches.Remove(target);
    }

    // What it runs into and can hit. Things on the same layer (allies) aren't rammed.
    private bool TryGetRamTarget(Collision2D collision, out IHittable target)
    {
        target = null;
        if (collision.gameObject.layer == gameObject.layer || coreModule == null)
            return false;
        target = collision.gameObject.GetComponent<IHittable>();
        return target != null;
    }


    public void SetTargetPosition(Vector2 targetPosition)
    {
        foreach (var module in ModuleManager.MovementModules)
            module.SetTargetPosition(targetPosition);
    }
}
