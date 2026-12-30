using System;
using UnityEngine;

// Enemies the ship destroys by ramming don't slow it down (Unstoppable Force). The collision has slowed it by the time
// the ram counts, so on the same frame it gets back the speed it had the frame before.
[Serializable]
public class RamThroughEffect : Effect
{
    [NonSerialized] private Ship ship;
    [NonSerialized] private Rigidbody2D body;
    [NonSerialized] private int ramsSeen;
    // The ship's own velocity as of the last frame, without its pushes, which stay as they are.
    [NonSerialized] private Vector2 lastVelocity;

    public override void ApplyToShip(Ship target)
    {
        ship = target;
        body = ship.GetComponent<Rigidbody2D>();
        ramsSeen = ship.RamCount;
    }

    public override bool Update(float delta)
    {
        bool rammed = ship.RamCount != ramsSeen;
        ramsSeen = ship.RamCount;

        Vector2 velocity = body.linearVelocity - ship.KnockbackVelocity;
        // Never slower: a burst may have started since.
        if (rammed && ship.LastRammed is Ship target && target.IsDead && lastVelocity.magnitude > velocity.magnitude)
        {
            velocity = lastVelocity;
            body.linearVelocity = velocity + ship.KnockbackVelocity;
        }
        lastVelocity = velocity;
        return base.Update(delta);
    }
}
