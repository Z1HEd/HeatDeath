using System.Collections.Generic;
using UnityEngine;

public class MineModule : ProjectileModule
{
    private readonly List<Projectile> activeMines = new List<Projectile>();

    // One mine in each direction of a throw: Projectile Count is the most mines on the field.
    protected override int ShotsPerDirection => 1;

    // A mine past the most allowed sets off the oldest.
    protected override void OnProjectileSpawned(Projectile projectile, int direction, int directions)
    {
        activeMines.RemoveAll(m => m == null || m.IsDead);
        activeMines.Add(projectile);

        while (activeMines.Count > Mathf.FloorToInt(projectileCount))
        {
            Projectile oldest = activeMines[0];
            activeMines.RemoveAt(0);
            oldest.EndEarly(oldest.transform.position);
        }
    }
}
