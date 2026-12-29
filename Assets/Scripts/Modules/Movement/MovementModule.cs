using UnityEngine;
using System.Collections.Generic;
public abstract class MovementModule : ModuleBase
{
    [SerializeField] protected ScalarStat maxSpeed = new ScalarStat(StatType.MaxSpeed, 10f, 0f);
    [Tooltip("How fast the ship loses speed it doesn't thrust against (the rigidbody's linear damping). Every ship " +
             "has some, so knockback fades on its own; thrust makes up for it while flying. Debuffs that leave a " +
             "ship drifting raise it, so it slows down to a stop.")]
    [SerializeField] private ScalarStat drag = new ScalarStat(StatType.Drag, 2f, 0f);
    [Tooltip("While true, nothing moves the ship: not its thrusters, pushes, or ships running into it (Fortress's " +
             "anchor). It still rams what runs into it.")]
    [SerializeField] private BoolStat anchored = new BoolStat(StatType.Anchored, false);

    protected Rigidbody2D body;
    // Where the ship's controls want it to go.
    protected Vector2 targetPosition;

    // The ship's speed, and its max speed before effects: thruster particles scale against it.
    public float Speed => body.linearVelocity.magnitude;
    public float BaseMaxSpeed => maxSpeed.BaseValue;
    protected float Drag => drag;

    // Pushes ride on top of the ship's own velocity (Ship.KnockbackVelocity). Thrusters steer, limit, and burst only
    // its own velocity, so they never cancel a push; it fades with drag instead.
    protected Vector2 Knockback => ship != null ? ship.KnockbackVelocity : Vector2.zero;
    protected Vector2 OwnVelocity => body.linearVelocity - Knockback;

    // The ship's own speed, pushes left out, as a share of its cruising speed: 1 at full speed (Steady Aim).
    public float SpeedShare => CruiseSpeed > 0f ? OwnVelocity.magnitude / CruiseSpeed : 1f;
    // The top speed of its normal flight.
    protected virtual float CruiseSpeed => maxSpeed;

    public void SetTargetPosition(Vector2 position) => targetPosition = position;

    private const float BrakingSafety = 0.9f;
    // How gently the ship settles on its target, in seconds. Longer, and it crawls back the last bit after a push (0.05
    // did, user); below half a physics step (0.01), and it trembles.
    private const float SettleTime = 0.025f;

    // The velocity that brings the ship to its target: up to top speed, slow enough to still brake in time. Close to
    // the target it falls evenly to 0. It used to jump between 0 and full thrust there, and a ship holding still
    // trembled after every push (user, 2026-12-29).
    protected Vector2 VelocityToTarget(float topSpeed, float maxAccel)
    {
        Vector2 toTarget = targetPosition - body.position;
        float distance = toTarget.magnitude;
        float brakingSpeed = Mathf.Sqrt(2f * maxAccel * distance) * BrakingSafety;
        return toTarget.normalized * Mathf.Min(topSpeed, brakingSpeed, distance / SettleTime);
    }

    protected override void Awake()
    {
        base.Awake();
        body = GetComponentInParent<Rigidbody2D>();
        targetPosition = body.position;
    }
    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);

        stats.Add(maxSpeed);
        stats.Add(drag);
        stats.Add(anchored);
    }

    protected override void OnStatsChanged()
    {
        body.linearDamping = drag;
        // The body's position is frozen; its rotation keeps the prefab's setting.
        bool wasAnchored = (body.constraints & RigidbodyConstraints2D.FreezePosition) != 0;
        body.constraints = anchored
            ? body.constraints | RigidbodyConstraints2D.FreezePosition
            : body.constraints & ~RigidbodyConstraints2D.FreezePosition;
        // Anchoring drops the motion it had, pushes included, so none of it carries on when the anchor ends.
        if (anchored && !wasAnchored && ship != null)
            ship.ScaleVelocity(0f);
    }
}
   