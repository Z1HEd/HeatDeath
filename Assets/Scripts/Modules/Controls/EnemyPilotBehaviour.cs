using UnityEngine;
using UnityEngine.Serialization;

// How an enemy flies, set per prefab (Docs/Design.md → "Enemy behaviour"): it keeps a band of distance from the
// player (or a second band it alternates with), on any side or right above it, and drifts a little. A burst thruster
// dashes whenever its spot jumps (lunges, band changes). It picks its spot inside the play area, trying other
// angles on its band when the ideal one is outside, so it never presses against a wall; a ship above the player comes
// closer on its line of fire first. A ship at the top holds a row there and only follows the player sideways.
public class EnemyPilotBehaviour : ControlBehaviour
{
    // What the ship does when the player comes closer than the band.
    public enum Attitude
    {
        Evasive, // Backs off to the band.
        Steady,  // Holds its ground.
        Lunge,   // Charges through the player when it's within reach, on a cooldown; otherwise backs off.
        Rammer   // Always flies at the player; ignores the band.
    }

    public enum Side
    {
        Any,   // Keeps whatever angle it has around the player.
        Above, // Stays above the player, within the spread.
        Top    // Holds a row near the top of the play area and slides sideways to stay over the player, whatever the
               // distance: for ships whose weapons fire straight down (user). Ignores the band and the attitude.
    }

    // The gap it keeps between its hull and the walls, in world units, so ships don't scrape them.
    private const float WallGap = 0.4f;
    // Angle steps when the ideal spot is outside the play area.
    private const float SearchStep = 10f;
    // How long it glides from one drift to the next, in seconds.
    private const float WanderGlide = 0.6f;

    [Header("Band")]
    [Tooltip("The distance from the player it keeps, in world units.")]
    [SerializeField, Min(0f)] private float minDistance = 4f;
    [SerializeField, Min(0f)] private float maxDistance = 6f;
    [SerializeField] private Attitude attitude = Attitude.Evasive;
    [SerializeField] private Side side = Side.Any;
    [Tooltip("Above: how far from straight above the player it may sit, in degrees.")]
    [SerializeField, Range(0f, 90f)] private float aboveSpread = 25f;
    [Tooltip("Above: when its band doesn't fit above the player (the player is high on the screen), it comes closer " +
             "straight above, down to this distance in world units, before it turns away from its line of fire.")]
    [SerializeField, Min(0f)] private float closestAbove = 3f;
    [Tooltip("Top: how far below the highest spot it can reach it holds its row, in world units. Give ships in one " +
             "wave different depths so their rows don't overlap.")]
    [SerializeField, Min(0f)] private float topDepth = 1f;

    [Header("Lunge")]
    [Tooltip("Lunge: it charges when the player is this close, in world units.")]
    [SerializeField, Min(0f)] private float lungeReach = 4f;
    [SerializeField, Min(0f)] private float lungeCooldown = 4f;
    [Tooltip("How far past the player the charge aims, in world units.")]
    [SerializeField, Min(0f)] private float lungeOvershoot = 1.5f;
    [Tooltip("The longest a charge lasts, in seconds; it ends sooner once the ship passes its aim.")]
    [SerializeField, Min(0.1f)] private float lungeDuration = 1f;

    [Header("Cycle")]
    [Tooltip("Alternates between the band above and this one, switching about every interval.")]
    [SerializeField] private bool cycle;
    [SerializeField, Min(0f)] private float cycleMinDistance = 2f;
    [SerializeField, Min(0f)] private float cycleMaxDistance = 3.5f;
    [Tooltip("Seconds between band changes, varied by up to a quarter either way.")]
    [SerializeField, Min(0.5f)] private float cycleInterval = 4f;

    [Header("Wander")]
    [Tooltip("How far it drifts around its spot, in world units. About 1.5 makes it erratic.")]
    [SerializeField, Min(0f)] private float wanderDistance = 0.4f;
    [Tooltip("Roughly how long it holds each drift before picking a new one, in seconds (varied by half either way).")]
    [SerializeField, Min(0.1f), FormerlySerializedAs("wanderPeriod")] private float wanderInterval = 3f;

    // The drift it holds, gliding from the previous one when it changes.
    private Vector2 wanderFrom, wanderTo;
    private float wanderChangedAt = float.NegativeInfinity, nextWanderChange;
    private CrowdBehaviour crowd;
    // Which way it last turned around the player to find a spot inside the area: +1 or −1.
    private float searchSide = 1f;
    private float lungeReadyTime;
    private float lungeEndTime = float.NegativeInfinity;
    private Vector2 lungePoint, lungeDirection;
    private bool onCycleBand;
    private float nextBandChange;

    protected override void Start()
    {
        base.Start();
        crowd = GetComponent<CrowdBehaviour>();
        nextBandChange = Time.time + NextCycleDelay();
    }

    private void FixedUpdate()
    {
        // A ghosted or untargetable player can't be found: the ship keeps its last spot.
        Player player = (ship as Enemy).Player;
        if (player == null || !player.IsTargetable)
            return;

        Vector2 playerPosition = player.transform.position;
        if (attitude == Attitude.Rammer)
        {
            ship.SetTargetPosition(KeepClear(playerPosition + CrowdOffset()));
            return;
        }

        if (side == Side.Top)
        {
            ship.SetTargetPosition(KeepClear(TopSpot(playerPosition) + Wander() + CrowdOffset()));
            return;
        }

        if (Lunging())
        {
            ship.SetTargetPosition(KeepClear(lungePoint));
            return;
        }

        Vector2 fromPlayer = (Vector2)transform.position - playerPosition;
        float distance = fromPlayer.magnitude;
        if (attitude == Attitude.Lunge && distance <= lungeReach && Time.time >= lungeReadyTime)
        {
            StartLunge(playerPosition, fromPlayer);
            ship.SetTargetPosition(KeepClear(lungePoint));
            return;
        }

        UpdateBand();
        float min = onCycleBand ? cycleMinDistance : minDistance;
        float max = onCycleBand ? cycleMaxDistance : maxDistance;
        float wanted = Mathf.Clamp(distance, min, max);
        if (attitude == Attitude.Steady && distance < min)
            wanted = distance;

        Vector2 spot = SpotInArea(playerPosition, PreferredDirection(fromPlayer), wanted) + Wander() + CrowdOffset();
        ship.SetTargetPosition(KeepClear(spot));
    }

    // Aims past the player, through it.
    private void StartLunge(Vector2 playerPosition, Vector2 fromPlayer)
    {
        lungeDirection = fromPlayer.sqrMagnitude > 0.0001f ? -fromPlayer.normalized : Vector2.down;
        lungePoint = playerPosition + lungeDirection * lungeOvershoot;
        lungeEndTime = Time.time + lungeDuration;
        lungeReadyTime = Time.time + lungeCooldown;
    }

    // A charge lasts until the ship passes its aim or runs out of time.
    private bool Lunging()
    {
        if (Time.time >= lungeEndTime)
            return false;
        if (Vector2.Dot(lungePoint - (Vector2)transform.position, lungeDirection) <= 0f)
            lungeEndTime = float.NegativeInfinity;
        return Time.time < lungeEndTime;
    }

    private void UpdateBand()
    {
        if (!cycle || Time.time < nextBandChange)
            return;
        onCycleBand = !onCycleBand;
        nextBandChange = Time.time + NextCycleDelay();
    }

    private float NextCycleDelay() => cycleInterval * Random.Range(0.75f, 1.25f);

    private Vector2 PreferredDirection(Vector2 fromPlayer)
    {
        Vector2 direction = fromPlayer.sqrMagnitude > 0.0001f ? fromPlayer.normalized : Vector2.up;
        if (side == Side.Any)
            return direction;

        float angle = Mathf.Clamp(Vector2.SignedAngle(Vector2.up, direction), -aboveSpread, aboveSpread);
        return Quaternion.Euler(0f, 0f, angle) * Vector2.up;
    }

    // The spot on the band nearest to the preferred angle that lies inside the play area. If none does (the band is
    // larger than the area), the ideal spot, which the caller clamps.
    private Vector2 SpotInArea(Vector2 playerPosition, Vector2 direction, float distance)
    {
        Vector2 ideal = playerPosition + direction * distance;
        if (ShipBounds.Instance == null)
            return ideal;

        Rect inner = ClearArea();
        if (inner.Contains(ideal))
            return ideal;

        // Above the player, it keeps its line of fire: closer on the same line, where the line meets the edge.
        float closest = Mathf.Min(closestAbove, distance);
        if (side == Side.Above && inner.Contains(playerPosition + direction * closest))
            return EdgeSpotAlong(inner, playerPosition, direction, closest, distance);

        // Turns away from the ideal angle in steps, the side it turned last time first, so it doesn't flip from one
        // side of the player to the other while both fit.
        for (float turn = SearchStep; turn <= 180f; turn += SearchStep)
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? searchSide : -searchSide;
                if (!inner.Contains(SpotAt(playerPosition, direction, distance, sign * turn)))
                    continue;
                searchSide = sign;
                // The turn one step back was outside: the spot slides along the wall instead of jumping a step.
                return EdgeSpot(inner, playerPosition, direction, distance, sign * (turn - SearchStep), sign * turn);
            }
        return ideal;
    }

    // The spot where the band crosses the area's edge, between a turn whose spot is outside and one whose spot is inside.
    private static Vector2 EdgeSpot(Rect inner, Vector2 playerPosition, Vector2 direction, float distance,
        float outsideTurn, float insideTurn)
    {
        for (int i = 0; i < 5; i++)
        {
            float middle = (outsideTurn + insideTurn) / 2f;
            if (inner.Contains(SpotAt(playerPosition, direction, distance, middle)))
                insideTurn = middle;
            else
                outsideTurn = middle;
        }
        return SpotAt(playerPosition, direction, distance, insideTurn);
    }

    // Its row near the top, right over the player. Without bounds, the far edge of its band straight above.
    private Vector2 TopSpot(Vector2 playerPosition)
    {
        if (ShipBounds.Instance == null)
            return playerPosition + Vector2.up * maxDistance;
        return new Vector2(playerPosition.x, ClearArea().yMax - topDepth);
    }

    // The farthest spot along the direction that's inside, between a distance whose spot is inside and one whose isn't.
    private static Vector2 EdgeSpotAlong(Rect inner, Vector2 playerPosition, Vector2 direction, float inside,
        float outside)
    {
        for (int i = 0; i < 6; i++)
        {
            float middle = (inside + outside) / 2f;
            if (inner.Contains(playerPosition + direction * middle))
                inside = middle;
            else
                outside = middle;
        }
        return playerPosition + direction * inside;
    }

    // The play area shrunk by its hull and the wall gap: where its centre can go without its hull touching a wall.
    private Rect ClearArea()
    {
        Rect area = ShipBounds.Instance.Area;
        float margin = Mathf.Min(ship.HullRadius + WallGap, area.width / 2f, area.height / 2f);
        return Rect.MinMaxRect(area.xMin + margin, area.yMin + margin, area.xMax - margin, area.yMax - margin);
    }

    // The final target, wander and crowd included, kept clear of the walls.
    private Vector3 KeepClear(Vector2 spot)
    {
        if (ShipBounds.Instance == null)
            return ClampToPlayArea(spot);
        Rect clear = ClearArea();
        return new Vector3(Mathf.Clamp(spot.x, clear.xMin, clear.xMax), Mathf.Clamp(spot.y, clear.yMin, clear.yMax),
            transform.position.z);
    }

    private static Vector2 SpotAt(Vector2 playerPosition, Vector2 direction, float distance, float turn) =>
        playerPosition + (Vector2)(Quaternion.Euler(0f, 0f, turn) * direction) * distance;

    // Without a crowd component, the ship ignores its allies.
    private Vector2 CrowdOffset() => crowd != null ? crowd.Offset() : Vector2.zero;

    // A random drift around the spot: held for a while, then a short glide to the next one.
    private Vector2 Wander()
    {
        if (wanderDistance <= 0f)
            return Vector2.zero;
        if (Time.time >= nextWanderChange)
        {
            wanderFrom = CurrentWander();
            wanderTo = Random.insideUnitCircle * wanderDistance;
            wanderChangedAt = Time.time;
            nextWanderChange = Time.time + wanderInterval * Random.Range(0.5f, 1.5f);
        }
        return CurrentWander();
    }

    private Vector2 CurrentWander() =>
        Vector2.Lerp(wanderFrom, wanderTo, Mathf.SmoothStep(0f, 1f, (Time.time - wanderChangedAt) / WanderGlide));
}
