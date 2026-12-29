using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// One tether (the Tether path, TetherEffect): a chain from a locked ship to one of its allies. Once the chain reaches
// the ally, it pulls it in, never closer than just short of the locked ship's hull, and keeps it within the distance
// pulled to (Ship.KeepWithin) until it runs out or either ship dies. A ship is held by one tether at a time.
public class Tether : MonoBehaviour
{
    // Room left between the two hulls at the closest.
    private const float Gap = 0.1f;

    private static readonly List<Tether> Active = new();

    private Ship centre, held;
    private LinkLine chain;
    // Lands as the pull starts (Hard Pull); null for none.
    private Attack hit;
    private float startDistance, closest;
    private float pull, pullTime, pullDelay, holdFor, age;
    private bool pulling;

    public static bool IsHeld(Ship ship) => Active.Exists(tether => tether.held == ship);

    // The ships tethered to this one now, as a new list, so hitting them can't change it (Shared Damage).
    public static List<Ship> HeldBy(Ship centre) =>
        Active.Where(tether => tether.centre == centre && tether.held != null).Select(tether => tether.held).ToList();

    // Pulls held in toward centre by pull units, over pullTime seconds, and holds it for holdFor seconds.
    public static void Bind(Ship centre, Ship held, float pull, float pullTime, float holdFor, Attack hit, LinkLine look)
    {
        var tether = new GameObject("Tether").AddComponent<Tether>();
        tether.centre = centre;
        tether.held = held;
        tether.pull = pull;
        tether.pullTime = pullTime;
        tether.holdFor = holdFor;
        tether.hit = hit;
        Active.Add(tether);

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
        if (age >= holdFor || centre == null || centre.IsDead || held == null || held.IsDead)
        {
            Destroy(gameObject);
            return;
        }
        if (pulling || age < pullDelay)
            return;
        // The pull jerks the chain as it starts.
        pulling = true;
        if (chain != null)
            chain.Tug();
        if (hit != null)
            held.TakeHit(hit);
    }

    private void FixedUpdate()
    {
        if (centre == null || held == null)
            return;
        float pulled = pull * Mathf.Clamp01((age - pullDelay) / pullTime);
        held.KeepWithin(centre.transform.position, Mathf.Max(startDistance - pulled, closest));
    }

    private void OnDestroy()
    {
        Active.Remove(this);
        if (chain != null)
            chain.Drop();
    }
}
