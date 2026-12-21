using UnityEngine;
using System.Collections.Generic;

public class BurstThrusterModule : MovementModule
{
    [Header("Steering Settings")]
    [SerializeField] private ScalarStat steeringThrust = new ScalarStat(StatType.Thrust, 0.05f, 0f);

    [Header("Burst Settings")]
    [SerializeField] private ScalarStat burstCooldown = new ScalarStat(StatType.Cooldown, 3f, 0f);
    [Tooltip("Drag while a burst coasts, until it slows to steering speed (normal drag after). Lower travels farther: " +
             "at 1, Bulwark's 15 burst covers about 5 units.")]
    [SerializeField] private float coastingDrag = 1f;
    [Tooltip("Given while the burst recharges, and taken away when it's ready (Bulwark's engine smokes). They end " +
             "with the recharge, so leave their durations infinite.")]
    [SerializeReference, SubclassSelector] private List<Effect> whileRecharging = new();

    private const float ThrustScale        = 100.0f;
    private const float StopDistance       = 0.2f;
    private const float BrakingSafety      = 0.9f;
    private const float SteeringSpeedRatio = 0.25f;

    // Steering between bursts: a burst counts as above full speed.
    protected override float CruiseSpeed => maxSpeed * SteeringSpeedRatio;

    private float cooldownTimer = 0f;
    private bool recharging;
    // Game time of the last burst, for BurstedWithinCondition.
    public float LastBurstTime { get; private set; } = float.NegativeInfinity;
    // After a burst, until the ship slows to steering speed.
    private bool coasting;

    // Ready to burst at once (InstantReloadEffect; Juggernaut's chain rams).
    public override void Reload() => cooldownTimer = 0f;

    private void Update()
    {
        if (steeringThrust <= 0f) // Stunned (thrust cut): no burst, and the cooldown pauses
            return;

        cooldownTimer -= Time.deltaTime;
        if (recharging && cooldownTimer <= 0f)
        {
            recharging = false;
            ship.EffectManager.ClearEffects(this);
        }

        if (cooldownTimer > 0f || Time.timeScale <= 0f)
            return;

        // The player bursts on any press off the ship itself; a pilot whenever its target jumps far enough.
        Vector2 target = targetPosition;
        float minDistance = StopDistance*maxSpeed;
        if (ship is Player)
        {
            if (!TryGetPressedPoint(out target))
                return;
            minDistance = ship.HullRadius;
        }

        Vector2 toTarget = target - body.position;
        if (toTarget.magnitude > minDistance)
        {
            // The burst sets its own velocity; a push the ship is carrying stays on top of it.
            body.linearVelocity = Knockback + toTarget.normalized * maxSpeed;
            coasting = true;
            LastBurstTime = Time.time;
            cooldownTimer = burstCooldown;
            recharging = true;
            ship.EffectManager.SetEffects(this, EmitEffects(whileRecharging));
        }
    }

    // The player bursts toward where a click or touch lands this frame, outside the UI.
    private static bool TryGetPressedPoint(out Vector2 point)
    {
        point = default;
        var pointer = UnityEngine.InputSystem.Pointer.current;
        // No UI in test scenes (LookTestBench).
        if (pointer == null || !pointer.press.wasPressedThisFrame
            || (GameUIController.Instance != null && GameUIController.Instance.IsCursorOverUI()))
            return false;

        point = Camera.main.ScreenToWorldPoint(pointer.position.ReadValue());
        return true;
    }


    private void FixedUpdate()
    {
        // A burst coasts: lighter drag, and braking only with the steering thrust that isn't there to fly against drag.
        float steeringMaxSpeed = maxSpeed * SteeringSpeedRatio;
        // A stun (thrust cut) ends it too, so a stunned ship drifts with drag as it should.
        if (coasting && (OwnVelocity.magnitude <= steeringMaxSpeed || steeringThrust <= 0f))
            coasting = false;
        body.linearDamping = coasting ? coastingDrag : Drag;
        float thrust = coasting ? Mathf.Max(steeringThrust - Drag * steeringMaxSpeed / ThrustScale, 0f) : steeringThrust;

        // Steering, like the burst, acts on the ship's own velocity only.
        Vector2 toTarget         = targetPosition - body.position;
        float   dist             = toTarget.magnitude;
        float   maxAccel         = (thrust * ThrustScale) / Mathf.Max(body.mass, 0.0001f);

        if (dist <= StopDistance)
        {
            Vector2 stopAccel = -OwnVelocity / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
            if (stopAccel.magnitude > maxAccel)
                stopAccel = stopAccel.normalized * maxAccel;

            body.AddForce(stopAccel * body.mass, ForceMode2D.Force);
            return;
        }

        float   allowedSpeed  = Mathf.Sqrt(2.0f * maxAccel * dist) * BrakingSafety;
        float   desiredSpeed  = Mathf.Min(steeringMaxSpeed, allowedSpeed);
        Vector2 desiredVel    = toTarget.normalized * desiredSpeed;
        Vector2 requiredAccel = (desiredVel - OwnVelocity) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);

        if (requiredAccel.magnitude > maxAccel)
            requiredAccel = requiredAccel.normalized * maxAccel;

        body.AddForce(requiredAccel * body.mass, ForceMode2D.Force);
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(steeringThrust);
        stats.Add(burstCooldown);
    }
}