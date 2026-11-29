using UnityEngine;

// How an enemy flies among its allies. Every enemy keeps a little spacing from all of them, so ships don't fly into each
// other; on top of that it can swarm together with them or spread out from them. EnemyPilotBehaviour adds its offset to
// the spot it picks.
public class CrowdBehaviour : MonoBehaviour
{
    public enum Tactic
    {
        Ignore, // Only keeps its spacing.
        Swarm,  // Also pulls toward the allies around it.
        Spread  // Keeps its distance from every ally within the radius.
    }

    [SerializeField] private Tactic tactic = Tactic.Ignore;
    [Tooltip("Swarm and Spread: allies within this distance count, in world units.")]
    [SerializeField, Min(0.1f)] private float radius = 3f;
    [Tooltip("The most the crowd moves its spot, in world units.")]
    [SerializeField, Min(0f)] private float strength = 1.5f;
    [Tooltip("The gap it keeps between its hull and every ally's, whatever the tactic, so ships don't fly into each " +
             "other, in world units. A swarm pulls together only down to this gap.")]
    [SerializeField, Min(0f)] private float spacing = 0.5f;
    [Tooltip("Swarm: it only pulls toward ships of its own kind (the same prefab). Spacing counts every ally.")]
    [SerializeField] private bool sameKindOnly;

    private Ship ship;

    private void Awake()
    {
        ship = GetComponent<Ship>();
    }

    // How far its allies move its spot.
    public Vector2 Offset()
    {
        EnemySpawnController spawner = EnemySpawnController.Instance;
        if (spawner == null || strength <= 0f)
            return Vector2.zero;

        Vector2 position = transform.position;
        Vector2 centre = Vector2.zero, push = Vector2.zero;
        int count = 0;
        float closest = float.PositiveInfinity;
        foreach (Enemy ally in spawner.AliveEnemies)
        {
            if (ally == null || ally == ship)
                continue;
            Vector2 away = position - (Vector2)ally.transform.position;
            float distance = away.magnitude;
            if (distance < 0.001f)
                continue;

            // Centre distance at which the hulls are the spacing apart.
            float apart = ship.HullRadius + ally.HullRadius + spacing;
            float pushReach = tactic == Tactic.Spread ? Mathf.Max(radius, apart) : apart;
            // Stronger the closer it is: full at contact, nothing at the edge of its reach.
            if (distance < pushReach)
                push += away / distance * (1f - distance / pushReach);
            if (tactic == Tactic.Swarm && distance <= radius && (!sameKindOnly || ally.Kind == ship.Kind))
            {
                centre += (Vector2)ally.transform.position;
                count++;
                closest = Mathf.Min(closest, apart);
            }
        }

        Vector2 offset = push * strength;
        // A swarm pulls toward its centre only down to the spacing, so the pull never beats the push.
        if (count > 0)
        {
            Vector2 toCentre = centre / count - position;
            float gap = toCentre.magnitude - closest;
            if (gap > 0f)
                offset += toCentre.normalized * gap;
        }
        return Vector2.ClampMagnitude(offset, strength);
    }
}
