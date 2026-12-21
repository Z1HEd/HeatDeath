using UnityEngine;
using System;
using System.Collections.Generic;

public abstract class WeaponModule : ModuleBase
{
    // The weapon's first child: where its shots start.
    protected Transform firePoint;
    // Where its shots leave, and which way it points: from the weapon toward this point.
    public Transform FirePoint => firePoint;
    [SerializeField] protected ResourceStat fireCooldown = new ResourceStat(StatType.Cooldown, 1f, 0f);
    [SerializeField] protected ScalarStat timeScale = new ScalarStat(StatType.TimeScale, 1f, 0f);
    [SerializeField] protected ScalarStat range = new ScalarStat(StatType.Range, 15f, 0f);
    public float Range => range;

    [SerializeField] protected BoolStat canAim = new BoolStat(StatType.CanAim, true);
    [Tooltip("Degrees per second it turns toward its target. 0: it faces it at once.")]
    [SerializeField, Min(0f)] private float turnSpeed;
    [Tooltip("How it ranks the targets in range, in order: the first decides, the next breaks its ties, and so on; " +
             "the closest breaks the last ties. Empty: the closest. Upgrades may put theirs first.")]
    [SerializeReference, SubclassSelector] private List<TargetPriority> targetPriorities = new();
    [Tooltip("Applied to each ship this weapon hits.")]
    [SerializeReference, SubclassSelector] private List<Effect> appliesEffects = new();

    // Every weapon's hit: what its shots hit with.
    [SerializeField] protected HitterStats hitterStats = new HitterStats(10f, 0f, StatType.ProjectileKnockback);

    // An attack fired now, from the fire point: what it hits with doesn't change while it flies.
    public Attack CreateAttack() => CreateAttack(firePoint.position);
    public Attack CreateAttack(Vector2 firedFrom) => CreateAttack(firedFrom, GetHitEffects());

    protected Attack CreateAttack(Vector2 firedFrom, HitEffects effects) => new Attack(hitterStats.Resolved(), effects,
        ModuleDefinition, ship, this, firedFrom, ShipSpeedShare());

    // How fast the ship flies against its cruising speed; 0 without thrusters. Read on every shot, so no list is built.
    private float ShipSpeedShare()
    {
        foreach (ModuleBase module in ship.ModuleManager.Modules)
            if (module is MovementModule movement)
                return movement.SpeedShare;
        return 0f;
    }

    // Every hit this weapon's attacks land comes back here. Each kill is an event of the weapon (ModuleEventCondition:
    // fire rate after kills).
    public virtual void OnHitLanded(IHittable target, in DamageTaken taken)
    {
        if (taken.Killed)
            RecordEvent(ModuleEvent.Kill);
    }

    // Fresh copies of the on-hit effects, own and granted by upgrades, for one attack. Each hit rolls the chances.
    protected HitEffects GetHitEffects() => EmitHitEffects(appliesEffects);
    // With one more set of effects rolled at its own chance, for weapons with a built-in chance effect.
    protected HitEffects GetHitEffects(float extraChance, IReadOnlyList<Effect> extra) =>
        EmitHitEffects(appliesEffects, extraChance, extra);

    protected RangeDetector rangeDetector;
    // What PickTarget ranks by: the granted priorities, then its own, rebuilt on every recalculation.
    private readonly List<TargetPriority> priorities = new();
    private IHittable currentTarget;
    // Its angle on its mount before it ever aims: where it turns back to with no target.
    private float restAngle;
    // Every frame, with CooldownLeft: the HUD button follows it.
    public event Action<float> OnCooldownChanged;

    protected int DetectLayer { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        firePoint = transform.GetChild(0);
        restAngle = transform.localEulerAngles.z;

        // Player weapons detect enemies, enemy weapons the player.
        DetectLayer = LayerMask.NameToLayer(ship is Player ? "DetectEnemy" : "DetectPlayer");
        gameObject.layer = DetectLayer;

        rangeDetector = RangeDetector.FindOrCreate(transform);
        rangeDetector.gameObject.layer = DetectLayer;
        rangeDetector.Initialize(range);
        rangeDetector.OnTargetExitedRange += exited =>
        {
            if (exited == currentTarget)
                currentTarget = null;
        };
    }

    protected override void Start()
    {
        base.Start();

        var sprite = GetComponent<SpriteRenderer>();
        if (sprite != null)
            ship.AddFlashRenderer(sprite);
    }

    // Stunned or jammed: its fire rate is cut to nothing.
    public bool IsStunned => timeScale <= 0f;
    public virtual bool CanFire => !IsStunned && fireCooldown.CurrentValue <= 0f;
    // The share of the cooldown left: 1 just after firing, 0 when ready.
    public float CooldownLeft => fireCooldown.Fraction;

    // Ready to fire at once (InstantReloadEffect).
    public override void Reload() => fireCooldown.AddCurrent(-fireCooldown.MaxValue);

    protected virtual void Update()
    {
        fireCooldown.Consume(Time.deltaTime, timeScale);
        OnCooldownChanged?.Invoke(CooldownLeft);
    }

    // Each firing is an event of the weapon (ModuleEventCondition: Spin-Up Motor), a whole volley counting once.
    protected virtual void Fire()
    {
        fireCooldown.ResetToMax();
        RecordEvent(ModuleEvent.Shot);
    }

    // Its target, kept until it dies, leaves range, or can't be targeted, unless the best target in range outranks it
    // by a priority set to retarget. Null with nothing in range.
    protected IHittable PickTarget()
    {
        IHittable best = rangeDetector.BestTarget(priorities);
        if (currentTarget == null || currentTarget.IsDead || !currentTarget.IsTargetable)
            currentTarget = best;
        else if (best != null && TargetPriority.Compare(best, currentTarget, priorities, transform.position,
                     out TargetPriority decidedBy) > 0 && decidedBy != null && decidedBy.Retarget)
            currentTarget = best;
        return currentTarget;
    }

    // Turns the weapon so its fire point faces the target, at its turn speed, unless it can't aim or is stunned. With no
    // target it turns back to how it sat on its mount, so the player's guns point up and an enemy's down, the way each
    // ship faces (user, F2).
    protected void AimAt(IHittable target)
    {
        if (!canAim || IsStunned)
            return;

        float angle = target != null
            ? Vector2.SignedAngle(firePoint.position - transform.position, target.transform.position - transform.position)
            : Mathf.DeltaAngle(transform.localEulerAngles.z, restAngle);
        if (turnSpeed > 0f)
        {
            float step = turnSpeed * Time.deltaTime;
            angle = Mathf.Clamp(angle, -step, step);
        }
        transform.Rotate(0f, 0f, angle);
    }

#if UNITY_EDITOR
    // The range in the scene view while the weapon or its ship is selected: the base range, or the current one in play.
    private void OnDrawGizmosSelected()
    {
        UnityEditor.Handles.color = Color.yellow;
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.forward,
            Application.isPlaying ? range : range.BaseValue);
    }
#endif


    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(fireCooldown);
        stats.Add(timeScale);
        stats.Add(range);
        stats.Add(canAim);
        hitterStats.CollectStats(stats);
    }

    // The priorities upgrades grant come before its own.
    protected override void OnStatsChanged()
    {
        rangeDetector.SetRadius(range);
        priorities.Clear();
        priorities.AddRange(GrantedTargetPriorities);
        foreach (TargetPriority priority in targetPriorities)
            if (priority != null)
                priorities.Add(priority);
    }
}

