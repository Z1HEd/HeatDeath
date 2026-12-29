using System.Collections.Generic;
using UnityEngine;

// A laser: its shots are beams (LaserProjectile) held on the gun that fired them, burning every enemy inside them while
// they last (user, F2: "lets rework the lazer so that it hits continuously"). How long they last and how often they
// burn are stats, so upgrades change them (Lasting Beam; Focused Beam shortens both the beam and the time between
// burns, so a beam keeps its burns, closer together); how wide they are is the prefab's. The reload counts from firing,
// so a beam that outlasts it keeps the laser always on: the next volley carries the beams on instead of new ones
// replacing them (user, F2: "it literally just always stays on").
public class LaserModule : ProjectileModule
{
    [Header("Beam")]
    [Tooltip("How wide each beam is, in world units: what it hits, and its look at full width.")]
    [SerializeField] private float beamWidth = 0.175f;
    [Tooltip("How long each beam lasts, in seconds.")]
    [SerializeField] private ScalarStat beamDuration = new ScalarStat(StatType.Lifetime, 1f, 0.05f);
    [Tooltip("Seconds between burns on an enemy that stays in a beam; the first lands as it touches the beam. Each " +
             "burn is a hit for the weapon's damage.")]
    [SerializeField] private ScalarStat hitInterval = new ScalarStat(StatType.HitInterval, 0.2f, 0.02f);

    private readonly List<LaserProjectile> beams = new();

    public float BeamWidth => beamWidth;
    public float BeamDuration => beamDuration;
    public float HitInterval => hitInterval;

    protected override void SpawnProjectiles(Vector3 position, Vector3 aimDirection)
    {
        // The last volley's beams still show: they carry on, unless the volley changed size (Full Spectrum).
        int volley = Mathf.Max(1, Mathf.FloorToInt(projectileCount)) * Mathf.Max(1, Mathf.FloorToInt(projectileDirections));
        if (beams.Count == volley && beams.TrueForAll(beam => beam != null))
        {
            Attack attack = CreateAttack(position);
            foreach (LaserProjectile beam in beams)
                beam.Continue(attack.Copy());
            return;
        }

        foreach (LaserProjectile beam in beams)
            if (beam != null)
                beam.End();
        beams.Clear();
        base.SpawnProjectiles(position, aimDirection);
    }

    protected override void OnProjectileSpawned(Projectile projectile, int direction, int directions) =>
        beams.Add((LaserProjectile)projectile);

    protected override void CollectStats(List<IStat> stats)
    {
        base.CollectStats(stats);
        stats.Add(beamDuration);
        stats.Add(hitInterval);
    }
}
