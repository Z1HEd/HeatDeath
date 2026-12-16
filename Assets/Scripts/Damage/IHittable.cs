using UnityEngine;

// Anything that can be hit: ships now; asteroids and destroyable projectiles later (user). Hitters, rams, hit
// conditions, and targeting work with it, so a new kind of target needs no change there. Implemented by components,
// which supply transform. Held as an IHittable, a destroyed one isn't == null: ask IsDead.
public interface IHittable
{
    Transform transform { get; }
    // Dead or destroyed.
    bool IsDead { get; }
    // Weapons, Tesla, homing, and ricochets may pick it.
    bool IsTargetable { get; }
    float MaxHull { get; }
    // Hull left, as a share of max hull.
    float HullShare { get; }
    float MaxShields { get; }
    // The shields that count right now: none while they're offline, or without any.
    float Shields { get; }
    // Hull and active shields left, as a share of both maxima together.
    float HullAndShieldsShare { get; }
    // Carries an on-hit debuff (Effect.IsDebuff), and how many kinds, told apart by their looks.
    bool IsDebuffed { get; }
    int DebuffKinds { get; }
    // Purple shields are up: on-hit effects and knockback don't reach it.
    bool BlocksControl { get; }

    // One hit of an attack, pushed along push (its length scales the push; none for a hit that doesn't push). Returns
    // what it took.
    DamageTaken TakeHit(Attack attack, Vector2 push = default);
}
