using UnityEngine;
using System;
using System.Collections.Generic;
using System.Collections;

// What one hit took from a ship.
public readonly struct DamageTaken
{
    // The module the damage came from, and the ship that fired (may be destroyed by now).
    public readonly ModuleDefinition Source;
    public readonly Ship Attacker;
    public readonly float Shields;
    public readonly float Hull;
    public readonly bool ShieldsBroken;
    // This hit took the hull to 0.
    public readonly bool Killed;
    // The attacker's prefab name, for statistics; readable even once it's destroyed.
    public string AttackerKind => (object)Attacker != null ? Attacker.Kind : null;

    public DamageTaken(ModuleDefinition source, Ship attacker, float shields, float hull, bool shieldsBroken, bool killed)
    {
        Source = source;
        Attacker = attacker;
        Shields = shields;
        Hull = hull;
        ShieldsBroken = shieldsBroken;
        Killed = killed;
    }
}

[RequireComponent(typeof(SpriteRenderer))]
public class ShipCoreModule : ModuleBase
{
    private static readonly int RippleOriginsId = Shader.PropertyToID("_RippleOrigins");
    private static readonly int RippleAgesId = Shader.PropertyToID("_RippleAges");
    // Ripples of recent hits drawn at once, oldest replaced first. Must match MAX_RIPPLES in ShipShield.shader.
    private const int MaxRipples = 4;
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
    private static readonly int CoverId = Shader.PropertyToID("_Cover");
    // Purple shields: the player's HUD bar and the shield's dark fill take this colour.
    public static readonly Color HardenedShieldColor = new Color(0.32f, 0.02f, 0.55f);
    // An enemy's thin bar over its hull: the dark fill colour barely shows there, so a brighter violet.
    public static readonly Color HardenedBarColor = new Color(0.75f, 0.35f, 1f);
    // Offline shields (Disrupted) flash on the bars, the HUD's and the enemies', instead of showing solid (user,
    // 2026-12-21): the bar's opacity now, 4 flashes a second.
    public static float OfflineShieldFlash => Mathf.Lerp(0.2f, 1f, Mathf.PingPong(Time.time * 8f, 1f));
    // Purple shields stand out more than blue ones: a dark shroud that covers the hull, a stronger flash, and a
    // bright rim. The ripples take the rim colour and glow like blue ones, transparent.
    private static readonly Color HardenedRimColor = new Color(0.85f, 0.4f, 1f);
    private const float HardenedFillAlpha = 0.7f;
    private const float DefaultFlashOpacity = 0.65f, HardenedFlashOpacity = 1f;

    [Header("Base Core Stats")]
    [SerializeField] private ResourceStat health = new ResourceStat(StatType.Health, 100f, 1f);
    [SerializeField] private ResourceStat shields = new ResourceStat(StatType.Shields, 100f, 0f);
    [Tooltip("Seconds without taking damage before shields recharge.")]
    [SerializeField] private ScalarStat shieldRegenDelay = new ScalarStat(StatType.ShieldRegenDelay, 3f, 0f);
    [Tooltip("Seconds a recharge takes from empty to full, so more max shields recharge just as fast.")]
    [SerializeField] private ScalarStat shieldRechargeTime = new ScalarStat(StatType.ShieldRechargeTime, 8f, 0.1f);
    [Tooltip("Multiplies the recharge rate. Upgrades raise it by +%, which grows linearly, unlike -% recharge time.")]
    [SerializeField] private ScalarStat shieldRechargeSpeed = new ScalarStat(StatType.ShieldRechargeSpeed, 1f, 0f);
    [Tooltip("Flat shields per second that always regenerate, even under fire.")]
    [SerializeField] private ScalarStat shieldRegen = new ScalarStat(StatType.ShieldRegen, 0f, 0f);
    [Tooltip("The same trickle as a percent of max shields per second, so it grows with them.")]
    [SerializeField] private ScalarStat shieldRegenPercent = new ScalarStat(StatType.ShieldRegenPercent, 0f, 0f);
    [Tooltip("Purple shields: while shields are up, on-hit effects don't apply (knockback does). Elites, bosses, " +
             "and player modules only, never swarms.")]
    [SerializeField] private BoolStat hardenedShields = new BoolStat(StatType.HardenedShields, false);
    [Tooltip("Disrupted: the shields that are left absorb nothing (all damage goes to the hull) and don't recharge.")]
    [SerializeField] private BoolStat shieldsOffline = new BoolStat(StatType.ShieldsOffline, false);
    [Tooltip("No weapon picks the ship as a target, but it stays solid: shots already flying still hit it (Reaper's " +
             "ambush, right after its Ghost ends).")]
    [SerializeField] private BoolStat untargetable = new BoolStat(StatType.Untargetable, false);
    [Tooltip("Flat hull per second that always regenerates, even under fire.")]
    [SerializeField] private ScalarStat hpRegen = new ScalarStat(StatType.HPRegen, 0f, 0f);
    [Tooltip("Hull regen as a percent of max hull per second, on top of the flat regen, so it grows with the hull.")]
    [SerializeField] private ScalarStat hpRegenPercent = new ScalarStat(StatType.HPRegenPercent, 0f, 0f);
    [Tooltip("Seconds without taking damage before the hull repairs, as shields recharge.")]
    [SerializeField] private ScalarStat hullRepairDelay = new ScalarStat(StatType.HullRepairDelay, 3f, 0f);
    [Tooltip("Seconds a repair takes from empty to full, so more max hull repairs just as fast.")]
    [SerializeField] private ScalarStat hullRepairTime = new ScalarStat(StatType.HullRepairTime, 50f, 0.1f);
    [Tooltip("Multiplies the repair rate. 0 (the default) means no repair: only ships and modules that grant it repair.")]
    [SerializeField] private ScalarStat hullRepairSpeed = new ScalarStat(StatType.HullRepairSpeed, 0f, 0f);
    [SerializeField] private BoolStat invincibility = new BoolStat(StatType.Invincibility,false);
    [Tooltip("Multiplies all damage this ship takes. Exposed debuffs raise it; modifiers with a hit condition (source " +
             "tags) change it only for the hits that meet it.")]
    [SerializeField] private ScalarStat damageTakenMultiplier = new ScalarStat(StatType.DamageTakenMultiplier, 1f, 0f);
    [Tooltip("Multiplies the damage the shields take, the same way.")]
    [SerializeField] private ScalarStat shieldDamageTaken = new ScalarStat(StatType.ShieldDamageTaken, 1f, 0f);
    [Tooltip("Multiplies the damage the hull takes, the same way.")]
    [SerializeField] private ScalarStat hullDamageTaken = new ScalarStat(StatType.HullDamageTaken, 1f, 0f);
    [Tooltip("Percent of the hull damage each hit takes that's dealt back to its attacker.")]
    [SerializeField] private ScalarStat hullDamageReflection = new ScalarStat(StatType.HullDamageReflection, 0f, 0f);
    [Tooltip("Percent of the shield damage each hit takes that's dealt back to its attacker.")]
    [SerializeField] private ScalarStat shieldDamageReflection = new ScalarStat(StatType.ShieldDamageReflection, 0f, 0f);
    [Tooltip("Percent of the damage this ship's hits deal (shields and hull) that it repairs as hull. Upgrades pick " +
             "which hits with a hit condition: a ShipCore source tag for rams and clinches.")]
    [SerializeField] private ScalarStat lifesteal = new ScalarStat(StatType.Lifesteal, 0f, 0f);
    [Tooltip("The same as Lifesteal, recharging shields instead (Shield Siphon).")]
    [SerializeField] private ScalarStat shieldLifesteal = new ScalarStat(StatType.ShieldLifesteal, 0f, 0f);
    [Tooltip("Percent less knockback from every push (Flat 50 = half). 100 or more ignores knockback.")]
    [SerializeField] private ScalarStat knockbackResistance = new ScalarStat(StatType.KnockbackResistance, 0f, 0f);
    [Tooltip("Multiplies all scrap the player gains. Unused on enemies.")]
    [SerializeField] private ScalarStat xpGain = new ScalarStat(StatType.XPGain, 1f, 0f);
    [Tooltip("Raises the weights of Rare and rarer upgrades in drafts, in percent. Unused on enemies.")]
    [SerializeField] private ScalarStat upgradeLuck = new ScalarStat(StatType.UpgradeLuck, 0f, 0f);

    [Header("Ramming")]
    [Tooltip("What its rams hit with.")]
    [SerializeField] private HitterStats ramming = new HitterStats(10f, 1f);
    [SerializeReference, SubclassSelector] private List<Effect> appliesEffects = new();
    [Tooltip("Closing speed at which a ram deals its full damage. Damage scales linearly with the speed, with no " +
             "cap and no minimum; the push and on-hit effects don't scale.")]
    [SerializeField] private float ramFullDamageSpeed = 6f;
    [Tooltip("While the ships stay in contact after a ram (a clinch), each hits the other this often, in seconds.")]
    [SerializeField] private float clinchInterval = 0.2f;
    [Tooltip("Share of a ram's full damage each clinch hit deals. Clinch hits don't push or apply on-hit effects.")]
    [SerializeField] private float clinchDamage = 0.1f;

    [Header("Shield Visual")]
    [Tooltip("Size of the shield overlay relative to the ship's sprite.")]
    [SerializeField] private float shieldScale = 1.12f;

    protected SpriteRenderer shieldRenderer;
    private Color defaultRimColor, defaultFillColor;
    private readonly Vector4[] rippleOrigins = new Vector4[MaxRipples];
    private readonly float[] rippleStartTimes = new float[MaxRipples];
    private int nextRipple;
    // Game time of the last hit that took shields or hull. Shields wait shieldRegenDelay after it, the hull
    // hullRepairDelay.
    private float lastDamageTime = float.NegativeInfinity;
    public event Action OnHPShieldsChanged;
    // Each hit that takes shields or health. Regen never raises it, and neither do hits while invincible.
    public event Action<DamageTaken> OnDamageTaken;
    // The same for every ship, with the ship that took it.
    public static event Action<Ship, DamageTaken> OnAnyDamageTaken;

    public float CurrentHealth => health.CurrentValue;
    public float CurrentShields => shields.CurrentValue;
    // The shields that count right now: none while they're offline (Disrupted), however many are left.
    // Anything that depends on shields being up reads this, not CurrentShields.
    public float ActiveShields => shieldsOffline ? 0f : shields.CurrentValue;
    public int CurrentMaxHealth => Mathf.RoundToInt(health.MaxValue);
    public int CurrentMaxShields => Mathf.RoundToInt(shields.MaxValue);
    public float HealthFraction => health.Fraction;
    public float MaxHealth => health.MaxValue;
    public float MaxShields => shields.MaxValue;
    // Hull and active shields left, as a share of both maxima together.
    public float PoolFraction => (health.CurrentValue + ActiveShields) / Mathf.Max(0.0001f, health.MaxValue + shields.MaxValue);
    public float ShieldFraction => shields.Fraction;
    public bool HasHardenedShields => hardenedShields;
    public bool ShieldsOffline => shieldsOffline;
    public bool Untargetable => untargetable;
    // Takes no damage from hits (ApplyDamage).
    public bool Invincible => invincibility;
    // The damage it blocked since it last became invincible, as it was dealt: before this ship's own damage reductions
    // (Payback).
    public float DamageBlocked { get; private set; }
    private bool wasInvincible;
    // Purple shields that are up: Ship ignores on-hit effects.
    public bool BlocksControl => hardenedShields && ActiveShields > 0f;
    // Shields per second right now: the trickle always, plus the recharge once the delay has passed.
    public float CurrentShieldRegen
    {
        get
        {
            if (shieldsOffline)
                return 0f;
            float rate = shieldRegen + shieldRegenPercent / 100f * shields.MaxValue;
            if (Time.time - lastDamageTime >= shieldRegenDelay)
                rate += shields.MaxValue / shieldRechargeTime * shieldRechargeSpeed;
            return rate;
        }
    }
    // Hull per second right now, the same way: the trickle always, plus the repair once the delay has passed.
    public float CurrentHPRegen
    {
        get
        {
            float rate = hpRegen + hpRegenPercent / 100f * health.MaxValue;
            if (Time.time - lastDamageTime >= hullRepairDelay)
                rate += health.MaxValue / hullRepairTime * hullRepairSpeed;
            return rate;
        }
    }
    // The share of each push that still reaches the ship.
    public float KnockbackTaken => Mathf.Clamp01(1f - knockbackResistance / 100f);
    public float XPGain => xpGain;
    public float UpgradeLuck => upgradeLuck;
    public bool IsFull => health.CurrentValue >= health.MaxValue && shields.CurrentValue >= shields.MaxValue;

    // Restores these percents of max hull and max shields at once (offline shields included: they're only offline).
    public void Repair(float hullPercent, float shieldsPercent)
    {
        health.AddCurrent(hullPercent / 100f * health.MaxValue);
        shields.AddCurrent(shieldsPercent / 100f * shields.MaxValue);
        OnHPShieldsChanged?.Invoke();
    }

    public float ClinchInterval => clinchInterval;
    // A ram's damage at full-damage speed, without bonuses that depend on the hit (Crushing Weight).
    public float RammingDamage => ramming.Damage.CurrentValue;

    // Ramming: this core hits whatever its ship runs into, from the ship, with no weapon. A ram pushes and applies the
    // on-hit effects in full; its share of the damage is linear in the closing speed, with no cap and no minimum.
    public Attack Ram(float closingSpeed) =>
        new Attack(ramming.Resolved(), EmitHitEffects(appliesEffects), ModuleDefinition, ship, null,
            ship.transform.position, 1f) { DamageScale = closingSpeed / Mathf.Max(ramFullDamageSpeed, 0.01f) };

    // A clinch hit, while the ships stay in contact: its share of a ram's damage, with no on-hit effects (and its
    // ship hands it over with no push).
    public Attack Clinch() =>
        new Attack(ramming.Resolved(), null, ModuleDefinition, ship, null, ship.transform.position, 1f)
            { DamageScale = clinchDamage };

    protected override void Awake()
    {
        base.Awake();
        shieldRenderer = GetComponent<SpriteRenderer>();

        // The shield is a copy of the ship's sprite, drawn by Custom/ShipShield above ship and guns.
        shieldRenderer.sprite = ship.GetComponent<SpriteRenderer>().sprite;
        // Own copy per ship: with one shared material, shields drew the newest ship's texture.
        shieldRenderer.sharedMaterial = Instantiate(Resources.Load<Material>("ShieldMaterial"));
        defaultRimColor = shieldRenderer.sharedMaterial.GetColor(RimColorId);
        defaultFillColor = shieldRenderer.sharedMaterial.GetColor(FillColorId);
        shieldRenderer.sortingLayerName = "Shields";
        shieldRenderer.sortingOrder = 0;
        transform.localScale = Vector3.one * shieldScale;
        // No ripple has started yet: unused slots draw nothing.
        Array.Fill(rippleStartTimes, float.NegativeInfinity);

        // Only drawn while flashing: the shader is too costly to run invisibly on every ship.
        shieldRenderer.enabled = false;
    }

    // Regeneration. The bars hear about it only when something actually changed: not while a recharge waits out its
    // delay, nor on ships without regen.
    private void Update()
    {
        float shieldsBefore = shields.CurrentValue, healthBefore = health.CurrentValue;
        if (shieldsBefore < shields.MaxValue)
            shields.AddCurrent(CurrentShieldRegen * Time.deltaTime);
        if (healthBefore < health.MaxValue)
            health.AddCurrent(CurrentHPRegen * Time.deltaTime);

        if (shields.CurrentValue != shieldsBefore || health.CurrentValue != healthBefore)
            OnHPShieldsChanged?.Invoke();
    }

    // Takes the attack's damage from shields, then hull. Returns what it took (nothing while invincible). The attack's
    // numbers are as it was made; this ship's own (damage taken, resistances) are as they are now.
    public DamageTaken ApplyDamage(Attack attack)
    {
        // The damage in its steps (HitModifier.Step): the damage, which this ship's damage taken multiplies, and the
        // true damage added after it, which nothing modifies (user). The attack's share (a Tesla jump, a clinch, a
        // tick) scales both.
        float damage = attack.Stats.Damage.For(attack, ship, out float trueDamage) * attack.DamageScale;
        trueDamage *= attack.DamageScale;
        if (invincibility)
        {
            DamageBlocked += damage + trueDamage;
            return default;
        }
        damage *= damageTakenMultiplier.For(attack, ship);

        float shieldsBefore = shields.CurrentValue, healthBefore = health.CurrentValue;
        bool hadShields = shieldsBefore > 0f;
        // The damage lands with its damage types and this ship's resistances, shields first. Offline shields take
        // none, as with a shield bypass.
        float shieldType = shieldsOffline ? 0f : attack.Stats.ShieldDamage.For(attack, ship);
        float toHull = shields.Consume(damage, shieldType, shieldDamageTaken.For(attack, ship));
        if (toHull > 0f)
            health.Consume(toHull, attack.Stats.HullDamage.For(attack, ship), hullDamageTaken.For(attack, ship));
        // Then the true damage, as it is: on the shields unless the damage bypassed them, the rest on the hull.
        float trueToHull = shields.Consume(trueDamage, shieldType > 0f ? 1f : 0f);
        if (trueToHull > 0f)
            health.Consume(trueToHull);
        // Before a save's repair, so the hit still counts all the hull it took.
        float hullTaken = healthBefore - health.CurrentValue;
        // A trigger on lethal hits (Unbreakable) leaves the ship at 1 hull, after any repair it hands out.
        if (healthBefore > 0f && health.CurrentValue <= 0f && ship.EffectManager.TrySaveFromDeath())
            health.AddCurrent(1f);

        // The shields flash when they took the whole hit. A tick of lingering damage isn't a hit (user, 2026-12-27): its
        // shorter flash never cuts off one that's running, and the recharge and repair delays don't restart, so damage
        // over time doesn't hold shields down.
        bool shieldsGone = shields.CurrentValue <= 0f;
        if (shieldsGone)
            HideShield();
        else if (toHull <= 0f && trueToHull <= 0f && !(attack.Lingering && shieldRenderer.enabled))
        {
            StopAllCoroutines();
            StartCoroutine(FlashShield(attack));
        }

        var taken = new DamageTaken(attack.Source, attack.Attacker, shieldsBefore - shields.CurrentValue,
            hullTaken, hadShields && shieldsGone,
            healthBefore > 0f && health.CurrentValue <= 0f);
        if (taken.Shields > 0f || taken.Hull > 0f)
        {
            if (!attack.Lingering)
                lastDamageTime = Time.time;
            OnDamageTaken?.Invoke(taken);
            OnAnyDamageTaken?.Invoke(ship, taken);
            // Only hits are reflected, not ticks of lingering damage (user, 2026-12-28).
            if (!attack.Lingering)
                Reflect(taken);
            // Reflected damage doesn't feed the reflecting ship's lifesteal.
            Ship attacker = attack.Attacker;
            if (!reflecting && attacker != null && attacker != ship && !attacker.IsDead && attacker.CoreModule != null)
                attacker.CoreModule.Leech(attack, ship, taken);
        }
        OnHPShieldsChanged?.Invoke();
        return taken;
    }

    // A ship rebuilt from another (core evolution) keeps the shares of hull and shields that one had left.
    public void SetShares(float hullShare, float shieldShare)
    {
        health.SetFraction(hullShare);
        shields.SetFraction(shieldShare);
        OnHPShieldsChanged?.Invoke();
    }

    // A hit this ship dealt took shields or hull from target: lifesteal repairs its share as hull, shield lifesteal
    // recharges its share as shields.
    private void Leech(Attack attack, IHittable target, in DamageTaken taken)
    {
        float dealt = taken.Shields + taken.Hull;
        float toHull = dealt * lifesteal.For(attack, target) / 100f;
        float toShields = dealt * shieldLifesteal.For(attack, target) / 100f;
        if (toHull <= 0f && toShields <= 0f)
            return;
        health.AddCurrent(toHull);
        shields.AddCurrent(toShields);
        OnHPShieldsChanged?.Invoke();
    }

    // Set while a reflected hit lands, so two reflecting ships don't send damage back and forth.
    private static bool reflecting;

    // Deals the reflected shares of a hit back to its attacker as true damage (user): no modifier changes it, not the
    // attacker's damage taken or resistances. No knockback.
    private void Reflect(in DamageTaken taken)
    {
        float amount = taken.Hull * hullDamageReflection / 100f + taken.Shields * shieldDamageReflection / 100f;
        Ship attacker = taken.Attacker;
        if (reflecting || amount <= 0f || attacker == null || attacker == ship || attacker.IsDead)
            return;

        Vector2 from = transform.position;
        reflecting = true;
        try { attacker.TakeHit(Attack.TrueDamage(amount, ModuleDefinition, ship, from)); }
        finally { reflecting = false; }
    }

    private void HideShield()
    {
        StopAllCoroutines();
        shieldRenderer.enabled = false;
    }

    // A tick's flash is brief and has no ripple: it comes from nowhere.
    private IEnumerator FlashShield(Attack attack)
    {
        const float HitDuration = 0.7f, TickDuration = 0.15f;
        // Each hit adds a ripple to the next slot. Rapid fire must not replace ripples that are still young, or
        // they'd never get to spread: at this interval, a slot is reused only after about one flash.
        const float MinRippleInterval = HitDuration / MaxRipples;
        Material shieldMaterial = shieldRenderer.sharedMaterial;
        shieldRenderer.enabled = true;

        float newestRippleStart = rippleStartTimes[(nextRipple + MaxRipples - 1) % MaxRipples];
        if (!attack.Lingering && Time.time - newestRippleStart >= MinRippleInterval)
        {
            rippleStartTimes[nextRipple] = Time.time;
            rippleOrigins[nextRipple] = WorldToSpriteTexels(attack.From);
            nextRipple = (nextRipple + 1) % MaxRipples;
            shieldMaterial.SetVectorArray(RippleOriginsId, rippleOrigins);
        }

        float flashStartTime = Time.time, duration = attack.Lingering ? TickDuration : HitDuration;
        for (float t = 0f; t < duration; t = Time.time - flashStartTime)
        {
            float opacity = hardenedShields ? HardenedFlashOpacity : DefaultFlashOpacity;
            shieldRenderer.color = new Color(1, 1, 1, opacity * (1f - t / duration));
            shieldMaterial.SetVector(RippleAgesId, RippleAges());
            yield return null;
        }

        shieldRenderer.enabled = false;
    }

    // Seconds since each ripple started. Unused slots get a large finite age, which the shader draws as nothing.
    private Vector4 RippleAges()
    {
        var ages = new Vector4();
        for (int i = 0; i < MaxRipples; i++)
            ages[i] = Mathf.Min(Time.time - rippleStartTimes[i], 1000f);
        return ages;
    }

    // Clamped to the sprite, so distant attackers (Tesla, ramming) ripple from the nearest side.
    private Vector2 WorldToSpriteTexels(Vector3 worldPoint)
    {
        Sprite sprite = shieldRenderer.sprite;
        Vector2 fromPivot = (Vector2)transform.InverseTransformPoint(worldPoint) * sprite.pixelsPerUnit;
        return sprite.pivot + Vector2.ClampMagnitude(fromPivot, sprite.rect.width * 0.5f);
    }

    protected override void OnDestroy()
    {
        Destroy(shieldRenderer.sharedMaterial);
        base.OnDestroy();
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(health);
        stats.Add(shields);
        stats.Add(shieldRegen);
        stats.Add(shieldRegenPercent);
        stats.Add(shieldRegenDelay);
        stats.Add(shieldRechargeTime);
        stats.Add(shieldRechargeSpeed);
        stats.Add(hardenedShields);
        stats.Add(shieldsOffline);
        stats.Add(untargetable);
        stats.Add(hpRegen);
        stats.Add(hpRegenPercent);
        stats.Add(hullRepairDelay);
        stats.Add(hullRepairTime);
        stats.Add(hullRepairSpeed);
        stats.Add(invincibility);
        stats.Add(damageTakenMultiplier);
        stats.Add(shieldDamageTaken);
        stats.Add(hullDamageTaken);
        stats.Add(hullDamageReflection);
        stats.Add(shieldDamageReflection);
        stats.Add(knockbackResistance);
        stats.Add(lifesteal);
        stats.Add(shieldLifesteal);
        stats.Add(xpGain);
        stats.Add(upgradeLuck);
        ramming.CollectStats(stats);
    }

    protected override void OnStatsChanged()
    {
        if (invincibility && !wasInvincible)
            DamageBlocked = 0f;
        wasInvincible = invincibility;

        // Added light alone can't show a dark colour, so purple shields' fill also covers the hull (_Cover).
        // Rim and ripples stay added light, so they glow over the dark fill.
        Material shieldMaterial = shieldRenderer.sharedMaterial;
        shieldMaterial.SetFloat(CoverId, hardenedShields ? 1f : 0f);
        shieldMaterial.SetColor(RimColorId, hardenedShields ? WithAlpha(HardenedRimColor, defaultRimColor.a) : defaultRimColor);
        shieldMaterial.SetColor(FillColorId, hardenedShields
            ? WithAlpha(HardenedShieldColor, HardenedFillAlpha) : defaultFillColor);

        OnHPShieldsChanged?.Invoke();
    }

    public static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
}
