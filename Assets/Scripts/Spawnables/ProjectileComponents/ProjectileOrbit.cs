using UnityEngine;

// Circles the ship that fired it (Orbital Mines). Its place on the ring starts in the direction it was thrown and turns
// around the ship at an even pace; it flies there and keeps to it as the ship moves. At the edge of the play area it
// slides along the edge instead of leaving the screen.
public class ProjectileOrbit : ProjectileComponent
{
    [Tooltip("World units from the ship's centre.")]
    [SerializeField, Min(0f)] private float radius = 2f;
    [Tooltip("Degrees per second around the ship.")]
    [SerializeField] private float turnSpeed = 90f;
    [Tooltip("Units per second at most, on the way to its place.")]
    [SerializeField, Min(0f)] private float maxSpeed = 12f;

    private Ship ship;
    private float angle;

    public override void OnLaunched(ProjectileModule gun)
    {
        ship = gun.Ship;
        angle = Vector2.SignedAngle(Vector2.up, projectile.Body.linearVelocity);
    }

    private void FixedUpdate()
    {
        angle += turnSpeed * Time.fixedDeltaTime;
        // While another component steers it to an enemy (ProjectileDrift) it leaves the ring. Without its ship it stays
        // where it is.
        if (projectile.IsDead || projectile.Target != null || ship == null)
            return;

        Vector2 place = ship.transform.position + Quaternion.Euler(0f, 0f, angle) * Vector3.up * radius;
        if (ShipBounds.Instance != null)
            place = ShipBounds.Instance.Clamp(place);
        Rigidbody2D body = projectile.Body;
        body.linearVelocity = Vector2.ClampMagnitude((place - body.position) / Time.fixedDeltaTime, maxSpeed);
    }
}
