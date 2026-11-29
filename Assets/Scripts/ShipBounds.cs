using System.Collections.Generic;
using UnityEngine;

// Keeps ships in the play area: walls a little beyond the camera's sides and top, and at the bottom HUD's edge,
// so no ship hides under the buttons and bars. The walls follow the game area and the HUD. Enemies spawn outside and fly in:
// until they're fully inside, they pass the walls and ignore knockback.
public class ShipBounds : MonoBehaviour
{
    private const float WallThickness = 1f;

    [Tooltip("How far the side and top walls sit beyond the camera's edges, in world units, so ships can leave the view " +
             "slightly. The bottom wall sits at the HUD.")]
    [SerializeField] private float overhang = 0.3f;

    public static ShipBounds Instance { get; private set; }

    // The world area inside the walls.
    public Rect Area { get; private set; }

    // Left, right, bottom, top.
    private readonly BoxCollider2D[] walls = new BoxCollider2D[4];
    // Ships flying in, with the colliders that pass the walls until they're inside.
    private readonly Dictionary<Ship, Collider2D[]> entering = new();

    private void Awake()
    {
        Instance = this;
        BoxCollider2D[] existing = GetComponents<BoxCollider2D>();
        for (int i = 0; i < walls.Length; i++)
            walls[i] = i < existing.Length ? existing[i] : gameObject.AddComponent<BoxCollider2D>();
    }

    // Placed before the first step, so steering never clamps to an empty area.
    private void Start()
    {
        PlaceWalls(PlayArea());
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Checked every step, like Pillarbox checks the screen: the game area and the HUD can change at any time.
    private void FixedUpdate()
    {
        Rect area = PlayArea();
        if (area != Area)
            PlaceWalls(area);
        ReleaseEnteredShips();
    }

    // The point moved into the area, for steering targets.
    public Vector2 Clamp(Vector2 point) => new(
        Mathf.Clamp(point.x, Area.xMin, Area.xMax),
        Mathf.Clamp(point.y, Area.yMin, Area.yMax));

    // The ship passes the walls and ignores knockback until it's fully inside.
    public void LetIn(Ship ship)
    {
        var colliders = new List<Collider2D>();
        foreach (Collider2D collider in ship.GetComponentsInChildren<Collider2D>())
            if (!collider.isTrigger)
                colliders.Add(collider);

        SetPassesWalls(colliders, true);
        ship.IgnoresKnockback = true;
        entering[ship] = colliders.ToArray();
    }

    private void ReleaseEnteredShips()
    {
        var inside = new List<Ship>();
        foreach (var pair in entering)
            if (pair.Key == null || IsInside(pair.Value))
                inside.Add(pair.Key);

        foreach (Ship ship in inside)
        {
            Collider2D[] colliders = entering[ship];
            entering.Remove(ship);
            if (ship == null)
                continue;
            SetPassesWalls(colliders, false);
            ship.IgnoresKnockback = false;
        }
    }

    private bool IsInside(Collider2D[] colliders)
    {
        foreach (Collider2D collider in colliders)
        {
            Bounds bounds = collider.bounds;
            if (!Area.Contains(bounds.min) || !Area.Contains(bounds.max))
                return false;
        }
        return true;
    }

    private void SetPassesWalls(IEnumerable<Collider2D> colliders, bool passes)
    {
        foreach (Collider2D collider in colliders)
            foreach (BoxCollider2D wall in walls)
                Physics2D.IgnoreCollision(collider, wall, passes);
    }

    // The camera's view above the HUD, widened by the overhang at the sides and top.
    private Rect PlayArea()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return Area;

        Rect free = GameUIController.Instance != null ? GameUIController.Instance.FreeArea : new Rect(0f, 0f, 1f, 1f);
        Vector2 min = cam.ViewportToWorldPoint(new Vector3(0f, free.yMin));
        Vector2 max = cam.ViewportToWorldPoint(new Vector3(1f, free.yMax));
        min.x -= overhang;
        max.x += overhang;
        max.y += overhang;
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void PlaceWalls(Rect area)
    {
        Area = area;
        float width = area.width + 2f * WallThickness;
        float height = area.height + 2f * WallThickness;
        Vector2 offset = -(Vector2)transform.position;

        PlaceWall(walls[0], new Vector2(area.xMin - WallThickness / 2f, area.center.y), new Vector2(WallThickness, height), offset);
        PlaceWall(walls[1], new Vector2(area.xMax + WallThickness / 2f, area.center.y), new Vector2(WallThickness, height), offset);
        PlaceWall(walls[2], new Vector2(area.center.x, area.yMin - WallThickness / 2f), new Vector2(width, WallThickness), offset);
        PlaceWall(walls[3], new Vector2(area.center.x, area.yMax + WallThickness / 2f), new Vector2(width, WallThickness), offset);
    }

    private static void PlaceWall(BoxCollider2D wall, Vector2 center, Vector2 size, Vector2 offset)
    {
        wall.offset = center + offset;
        wall.size = size;
    }
}
