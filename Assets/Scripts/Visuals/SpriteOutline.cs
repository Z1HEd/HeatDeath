using System.Collections.Generic;
using UnityEngine;

// A sprite's outline as its renderer draws it, for looks fitted to a hull (ChainWrap): the polygons of its physics
// shape, which Unity traces from its alpha, or its bounds without one. In world units, in the renderer's own axes,
// flipped as it's drawn.
public class SpriteOutline
{
    private readonly List<Vector2[]> shapes = new();

    // The middle of its bounds.
    public Vector2 Centre { get; }

    public SpriteOutline(SpriteRenderer renderer)
    {
        Sprite sprite = renderer.sprite;
        float scale = Mathf.Abs(renderer.transform.lossyScale.x);
        var flip = new Vector2(renderer.flipX ? -scale : scale, renderer.flipY ? -scale : scale);
        var points = new List<Vector2>();
        for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
        {
            sprite.GetPhysicsShape(i, points);
            var shape = new Vector2[points.Count];
            for (int j = 0; j < points.Count; j++)
                shape[j] = Vector2.Scale(points[j], flip);
            shapes.Add(shape);
        }
        if (shapes.Count == 0)
        {
            Bounds bounds = sprite.bounds;
            Vector2 min = Vector2.Scale(bounds.min, flip), max = Vector2.Scale(bounds.max, flip);
            shapes.Add(new[] { min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y) });
        }

        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        foreach (var point in Points())
        {
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }
        Centre = (low + high) * 0.5f;
    }

    // How far it reaches along a direction from a point, both ways.
    public void Extent(Vector2 from, Vector2 direction, out float min, out float max)
    {
        min = float.MaxValue;
        max = float.MinValue;
        foreach (var point in Points())
        {
            float along = Vector2.Dot(point - from, direction);
            min = Mathf.Min(min, along);
            max = Mathf.Max(max, along);
        }
    }

    // How far its farthest point is from a point.
    public float Reach(Vector2 from)
    {
        float reach = 0f;
        foreach (var point in Points())
            reach = Mathf.Max(reach, (point - from).magnitude);
        return reach;
    }

    // Where the line through a point along a direction first and last crosses it, in units along the line.
    public bool Span(Vector2 through, Vector2 along, out float start, out float end)
    {
        start = float.MaxValue;
        end = float.MinValue;
        foreach (var shape in shapes)
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i] - through, b = shape[(i + 1) % shape.Length] - through;
                // The edge crosses the line where its ends lie on opposite sides of it.
                float sideA = along.x * a.y - along.y * a.x, sideB = along.x * b.y - along.y * b.x;
                if (sideA * sideB > 0f || sideA == sideB)
                    continue;
                float u = Vector2.Dot(Vector2.Lerp(a, b, sideA / (sideA - sideB)), along);
                start = Mathf.Min(start, u);
                end = Mathf.Max(end, u);
            }
        return end > start;
    }

    private IEnumerable<Vector2> Points()
    {
        foreach (var shape in shapes)
            foreach (var point in shape)
                yield return point;
    }
}
