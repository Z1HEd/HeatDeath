using System.Collections.Generic;
using UnityEngine;

// What can be hit inside a trigger circle, centred on its parent (a weapon, a missile). Its layer decides what counts.
[RequireComponent(typeof(CircleCollider2D))]
public class RangeDetector : MonoBehaviour
{
    private CircleCollider2D circleCollider;
    private readonly List<IHittable> tracked = new List<IHittable>();
    // The tracked ones that can be targeted now: a ship that turns into a ghost (or untargetable) inside the circle
    // stays tracked, so it counts again once it's back, but no weapon picks it meanwhile.
    private readonly List<IHittable> targets = new List<IHittable>();

    // The detector under parent, made if it has none.
    public static RangeDetector FindOrCreate(Transform parent)
    {
        var detector = parent.GetComponentInChildren<RangeDetector>(true);
        if (detector == null)
        {
            detector = new GameObject("RangeDetector").AddComponent<RangeDetector>();
            detector.transform.SetParent(parent, false);
        }
        return detector;
    }

    // Without a detector, once: what can be hit on these layers within the radius of a point, the dead left out, closest
    // first.
    public static List<IHittable> HittablesAround(Vector2 at, float radius, int targetMask)
    {
        var found = new List<IHittable>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(at, radius, targetMask))
        {
            var target = col.GetComponent<IHittable>();
            if (target != null && !target.IsDead && !found.Contains(target))
                found.Add(target);
        }
        found.Sort((a, b) => ((Vector2)a.transform.position - at).sqrMagnitude
            .CompareTo(((Vector2)b.transform.position - at).sqrMagnitude));
        return found;
    }

    public void Initialize(float radius)
    {
        tracked.Clear();
        circleCollider = GetComponent<CircleCollider2D>();
        circleCollider.isTrigger = true;
        circleCollider.offset = Vector2.zero;
        SetRadius(radius);
    }

    // In world units, however big its parent is drawn (a small rocket, a Nuke).
    public void SetRadius(float radius) => circleCollider.radius = radius / Mathf.Abs(transform.lossyScale.x);

    // The target to go for: the held one until it dies, leaves range, or can't be targeted, unless another outranks it
    // by a priority set to retarget. Null with nothing in range.
    public IHittable Pick(IHittable held, IReadOnlyList<TargetPriority> priorities)
    {
        IHittable best = BestTarget(priorities);
        if (held == null || !targets.Contains(held))
            return best;

        bool outranked = TargetPriority.Compare(best, held, priorities, transform.position,
            out TargetPriority decidedBy) > 0;
        return outranked && decidedBy != null && decidedBy.Retarget ? best : held;
    }

    // The target that ranks highest by the priorities in order, the closest of equals (TargetPriority.Compare).
    private IHittable BestTarget(IReadOnlyList<TargetPriority> priorities)
    {
        IHittable best = null;
        foreach (var target in Targets)
            if (best == null || TargetPriority.Compare(target, best, priorities, transform.position, out _) > 0)
                best = target;
        return best;
    }

    // Everything in range that can be targeted: dead, destroyed, ghost, and untargetable ones left out. Copy it before
    // hitting them: a kill can change it.
    public IReadOnlyList<IHittable> Targets
    {
        get
        {
            tracked.RemoveAll(target => target.IsDead);
            targets.Clear();
            foreach (var target in tracked)
                if (target.IsTargetable)
                    targets.Add(target);
            return targets;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var target = other.GetComponent<IHittable>();
        if (target != null && !tracked.Contains(target))
            tracked.Add(target);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var target = other.GetComponent<IHittable>();
        if (target != null)
            tracked.Remove(target);
    }
}
