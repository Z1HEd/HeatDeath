using System.Collections.Generic;
using UnityEngine;

// One tether (the Tether path, TetherEffect): a chain from a locked ship to one of its allies. Once the chain reaches
// the ally, it pulls it in (Pulls), never closer than just short of the locked ship's hull, and keeps it within the
// distance pulled to (Ship.KeepWithin) until it runs out or either ship dies. A ship is held by one tether at a time.
public class Tether : MonoBehaviour
{
    // How a tether pulls: First units, then Echoes more pulls of Echo units each (Echoing Pull), each starting
    // Interval seconds after the one before. Every pull takes PullTime seconds.
    public struct Pulls
    {
        public float First, Echo, Interval, PullTime;
        public int Echoes;

        // Units pulled in by t seconds after the first pull started.
        public float By(float t)
        {
            float pulled = First * Share(t);
            for (int i = 1; i <= Echoes; i++)
                pulled += Echo * Share(t - i * Interval);
            return pulled;
        }

        private float Share(float t) => PullTime > 0f ? Mathf.Clamp01(t / PullTime) : t >= 0f ? 1f : 0f;
    }

    // Room left between the two hulls at the closest.
    private const float Gap = 0.1f;

    private static readonly HashSet<Ship> Held = new();

    private Ship centre, held;
    private LinkLine chain;
    private Pulls pulls;
    private float startDistance, closest;
    private float pullDelay, holdFor, age;
    private int tugs;

    public static bool IsHeld(Ship ship)
    {
        Held.RemoveWhere(s => s == null);
        return Held.Contains(ship);
    }

    // Pulls held in toward centre and holds it for holdFor seconds.
    public static void Bind(Ship centre, Ship held, Pulls pulls, float holdFor, LinkLine look)
    {
        var tether = new GameObject("Tether").AddComponent<Tether>();
        tether.centre = centre;
        tether.held = held;
        tether.pulls = pulls;
        tether.holdFor = holdFor;
        Held.Add(held);

        float distance = Vector2.Distance(centre.transform.position, held.transform.position);
        tether.startDistance = distance;
        tether.closest = Mathf.Min(distance, centre.HullRadius + held.HullRadius + Gap);
        if (look == null)
            return;
        tether.chain = Instantiate(look);
        tether.chain.Hold(centre.transform, held.transform);
        tether.pullDelay = tether.chain.HeadTime;
    }

    private void Update()
    {
        age += Time.deltaTime;
        // Each pull jerks the chain as it starts.
        while (chain != null && tugs <= pulls.Echoes && age - pullDelay >= tugs * pulls.Interval)
        {
            chain.Tug();
            tugs++;
        }
        if (age >= holdFor || centre == null || centre.IsDead || held == null || held.IsDead)
            Destroy(gameObject);
    }

    private void FixedUpdate()
    {
        if (centre == null || held == null)
            return;
        float reach = Mathf.Max(startDistance - pulls.By(age - pullDelay), closest);
        held.KeepWithin(centre.transform.position, reach);
    }

    private void OnDestroy()
    {
        Held.Remove(held);
        if (chain != null)
            chain.Drop();
    }
}
