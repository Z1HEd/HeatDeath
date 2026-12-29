using UnityEngine;
using System.Collections.Generic;

// Steers the ship toward its target at up to its max speed, braking in time to stop there. It controls only the
// ship's own velocity: a push rides on top until drag fades it (MovementModule.Knockback).
public class ThrusterModule : MovementModule
{
    [Header("Thruster Settings")]
    [SerializeField] private ScalarStat thrust = new ScalarStat(StatType.Thrust, 0.5f, 0f);

    private const float ThrustScale = 100.0f;

    private void FixedUpdate()
    {
        float maxAccel = (thrust * ThrustScale) / Mathf.Max(body.mass, 0.0001f);

        Vector2 requiredAccel = (VelocityToTarget(maxSpeed, maxAccel) - OwnVelocity) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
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
