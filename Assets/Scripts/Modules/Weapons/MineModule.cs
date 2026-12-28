using System.Collections.Generic;
using UnityEngine;

public class MineModule : ProjectileModule
{
    private readonly List<Projectile> activeMines = new List<Projectile>();

    // One mine per throw: Projectile Count is the most mines on the field.
    protected override void SpawnProjectiles(Vector3 position, Vector3 aimDirection) =>
        SpawnProjectile(position, aimDirection, 0, 1);

    // A mine past the most allowed sets off the oldest.
    protected override void OnProjectileSpawned(Projectile projectile, int direction, int directions)
    {
        activeMines.RemoveAll(m => m == null);
        activeMines.Add(projectile);

        while (activeMines.Count > Mathf.FloorToInt(projectileCount))
        {
            Projectile oldest = activeMines[0];
            activeMines.RemoveAt(0);
            oldest.EndEarly(oldest.transform.position);
        }
    }
}
