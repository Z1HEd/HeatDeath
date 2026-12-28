using System;
using UnityEngine;

// The route homing projectiles take to their target: without one they fly straight at it. Upgrades give it to their gun
// (ProjectileRouteEffect). All its projectiles share it, so it stores nothing.
[Serializable]
public abstract class ProjectileRoute
{
    [Tooltip("How many times as fast the projectiles turn.")]
    [SerializeField, Min(0f)] private float turnFactor = 1f;
    public float TurnFactor => turnFactor;

    // Where a projectile at this position, flying this way, should head to reach the target.
    public abstract Vector2 AimPoint(Vector2 target, Vector2 position, Vector2 velocity, float turnRadius);
}

// Past the target's side, up, and back down on it, to hit it from behind (Flank Seekers). Behind is above, as for
// backstabs.
[Serializable]
public class FlankingProjectileRoute : ProjectileRoute
{
    [Tooltip("How far it stays clear of the target's side on the way.")]
    [SerializeField, Min(0f)] private float clearance = 2f;

    public override Vector2 AimPoint(Vector2 target, Vector2 position, Vector2 velocity, float turnRadius)
    {
        float beside = target.x + (position.x < target.x ? -clearance : clearance);
        if (position.y < target.y)
            return new Vector2(beside, target.y);

        // Turning back any lower, it would circle around the target.
        bool isClimbing = velocity.y > 0f && position.y < target.y + turnRadius;
        return isClimbing ? new Vector2(beside, position.y + turnRadius) : target;
    }
}
