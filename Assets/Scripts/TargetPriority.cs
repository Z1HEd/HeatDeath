using System;
using System.Collections.Generic;
using UnityEngine;

// One way to rank the targets in range (user, F2: "a simple sorting function for the range detector could cover this
// and many similar mechanics"). A weapon lists them in order: the first decides, the next breaks its ties, and so on,
// and the closest breaks the last ties (Compare). Each gives every target a score, the highest first.
[Serializable]
public abstract class TargetPriority
{
    [Tooltip("On: the weapon switches to a target that ranks higher by this, even while it holds one. Off: it keeps " +
             "its target until it dies, leaves range, or can't be targeted.")]
    [SerializeField] private bool retarget;

    public virtual bool Retarget => retarget;

    public abstract float Score(IHittable target, Vector2 from);

    // Above 0 when a ranks higher than b, seen from a point: by each priority in order, then the closer one.
    // decidedBy is the priority where they first differ, or null when only the distance tells them apart.
    public static int Compare(IHittable a, IHittable b, IReadOnlyList<TargetPriority> priorities, Vector2 from,
        out TargetPriority decidedBy)
    {
        foreach (TargetPriority priority in priorities)
        {
            int byPriority = priority.Score(a, from).CompareTo(priority.Score(b, from));
            if (byPriority != 0)
            {
                decidedBy = priority;
                return byPriority;
            }
        }
        decidedBy = null;
        return DistanceSqr(b, from).CompareTo(DistanceSqr(a, from));
    }

    private static float DistanceSqr(IHittable target, Vector2 from) =>
        ((Vector2)target.transform.position - from).sqrMagnitude;
}

// Shields up first (Shield Hunter).
[Serializable]
public class ShieldsUp : TargetPriority
{
    public override float Score(IHittable target, Vector2 from) => target.Shields > 0f ? 1f : 0f;
}

// The most max shields first (Thunder Spear, Seeker Beam). Rounded, so ships of one kind tie and the next priority (or
// the distance) decides between them.
[Serializable]
public class MostMaxShields : TargetPriority
{
    public override float Score(IHittable target, Vector2 from) => Mathf.Round(target.MaxShields);
}

// The closest first. The closest breaks the last ties anyway, so it's listed only to switch to whatever is closest
// (Retarget on: Tesla).
[Serializable]
public class Closest : TargetPriority
{
    public override float Score(IHittable target, Vector2 from) =>
        -((Vector2)target.transform.position - from).sqrMagnitude;
}

// The one the fewest homing shots go after first, so a volley spreads out over the enemies (Spreading Swarm).
[Serializable]
public class FewestShotsAfter : TargetPriority
{
    public override float Score(IHittable target, Vector2 from) =>
        -ProjectileHoming.ShotsAfter(target);
}
