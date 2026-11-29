using UnityEngine;
using System.Collections.Generic;

// Steers the ship toward its target at up to its max speed, braking in time to stop there. It controls only the
// ship's own velocity: a push rides on top until drag fades it (MovementModule.Knockback).
public class ThrusterModule : MovementModule
{
    [Header("Thruster Settings")]
    [SerializeField] private ScalarStat thrust = new ScalarStat(StatType.Thrust, 0.5f, 0f);

    private const float ThrustScale = 100.0f;
    private const float StopDistance = 0.1f;
    private const float BrakingSafety = 0.9f;

    private void FixedUpdate()
    {
        Vector2 toTarget = targetPosition - body.position;
        float dist = toTarget.magnitude;
        float maxAccel = (thrust * ThrustScale) / Mathf.Max(body.mass, 0.0001f);

        // Close enough: stop. Otherwise fly at the speed that still lets it brake before the target.
        Vector2 desiredVelocity = Vector2.zero;
        if (dist > StopDistance)
        {
            float allowedSpeed = Mathf.Sqrt(2.0f * maxAccel * dist) * BrakingSafety;
            desiredVelocity = toTarget / dist * Mathf.Min(maxSpeed, allowedSpeed);
        }

        Vector2 requiredAccel = (desiredVelocity - OwnVelocity) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
        if (requiredAccel.magnitude > maxAccel)
            requiredAccel = requiredAccel.normalized * maxAccel;
        body.AddForce(requiredAccel * body.mass, ForceMode2D.Force);

        // Its own speed stays within its max; a push may carry it faster.
        Vector2 own = OwnVelocity;
        if (own.magnitude > maxSpeed)
            body.linearVelocity = Knockback + own.normalized * maxSpeed;
    }

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(thrust);
    }
}
