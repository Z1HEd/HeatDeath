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

    public event System.Action<IHittable> OnTargetExitedRange;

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

    public void Initialize(float radius)
    {
        tracked.Clear();
        circleCollider = GetComponent<CircleCollider2D>();
        circleCollider.isTrigger = true;
        circleCollider.offset = Vector2.zero;
        SetRadius(radius);
    }

    public void SetRadius(float radius) => circleCollider.radius = radius;

    public IHittable GetClosestTarget()
    {
        IHittable closest = null;
        float closestSqr = float.MaxValue;
        foreach (var target in Targets)
        {
            float sqr = (target.transform.position - transform.position).sqrMagnitude;
            if (sqr < closestSqr)
            {
                closestSqr = sqr;
                closest = target;
            }
        }
        return closest;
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
        if (target == null)
            return;

        tracked.Remove(target);
        OnTargetExitedRange?.Invoke(target);
    }
}
