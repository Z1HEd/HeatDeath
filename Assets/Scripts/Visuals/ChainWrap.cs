using UnityEngine;

// On a StatusVisual prefab: Chain Grappler's chain wound around the ship, drawn by ChainWrap.shader. Over Snap Time its
// loops wind on loose one after another, then snap tight across the hull and hold: the lock. One look covers the
// closing and the lock, so the chain plays through both. This picks each loop's line across the hull, ending where it
// meets the hull's outline (SpriteOutline), and draws the loops on two sheets: their upper halves over the ship, their
// lower halves under its hull sprite, which hides them, so the chain goes behind it.
public class ChainWrap : MonoBehaviour
{
    // Must match MAX_STRANDS in ChainWrap.shader.
    private const int MaxStrands = 4;

    private static readonly int PhaseId = Shader.PropertyToID("_Phase");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static readonly int FrontId = Shader.PropertyToID("_Front");
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int StrandCountId = Shader.PropertyToID("_StrandCount");
    private static readonly int StrandDataId = Shader.PropertyToID("_StrandData");

    [SerializeField] private Material material;
    [Tooltip("A 1-unit sprite to draw the material on (the circle).")]
    [SerializeField] private Sprite sprite;
    [Tooltip("Seconds until the chain is tight: the delay before the lock (Chain Grappler).")]
    [SerializeField] private float snapTime = 0.5f;
    [SerializeField, Range(1, MaxStrands)] private int loops = 3;
    [Tooltip("How far from the hull's middle a loop may cross it, as a share of the hull's half-width across the loop.")]
    [SerializeField, Range(0f, 0.9f)] private float spread = 0.5f;
    [Tooltip("Where the loops' upper halves are drawn: over the hull and its weapons.")]
    [SerializeField] private string frontLayer = "Shields";
    [SerializeField] private int frontOrder = 10;

    private StatusVisual look;
    private SpriteRenderer front, back;
    private MaterialPropertyBlock block;
    private float age;

    private void Start()
    {
        var ship = GetComponentInParent<Ship>();
        look = GetComponent<StatusVisual>();
        var hull = ship != null ? ship.GetComponent<SpriteRenderer>() : null;
        if (look == null || material == null || hull == null || hull.sprite == null)
            return;

        // In the ship's own axes: the sheets turn and flip with it.
        var outline = new SpriteOutline(hull);
        var strands = new Vector4[MaxStrands];
        float firstAngle = Random.value * Mathf.PI * 2f;
        // Spread over half a turn (a loop crosses both ways), each turned a little.
        for (int i = 0; i < loops; i++)
            strands[i] = Loop(outline, firstAngle + Mathf.PI * i / loops + Random.Range(-0.2f, 0.2f));

        block = new MaterialPropertyBlock();
        block.SetFloat(SeedId, Random.value);
        block.SetVector(CenterId, outline.Centre);
        block.SetFloat(StrandCountId, loops);
        block.SetVectorArray(StrandDataId, strands);

        // Room for the loose loops: past the hull's ends, bowed out, and waving.
        float reach = outline.Reach(Vector2.zero) + material.GetFloat("_Overhang") + material.GetFloat("_Bulge")
                    + material.GetFloat("_Wobble") + material.GetFloat("_LinkWidth");
        back = MakeSheet("Under", hull.sortingLayerID, hull.sortingOrder - 1, reach);
        front = MakeSheet("Over", SortingLayer.NameToID(frontLayer), frontOrder, reach);
    }

    // A loop's line across the hull at that angle, off its middle by up to Spread: (angle, offset across from the
    // outline's centre, start and end along the line where it meets the outline).
    private Vector4 Loop(SpriteOutline outline, float angle)
    {
        var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        var across = new Vector2(-along.y, along.x);
        outline.Extent(outline.Centre, across, out float acrossMin, out float acrossMax);
        float middle = (acrossMin + acrossMax) * 0.5f;
        float offset = middle + Random.Range(-spread, spread) * (acrossMax - acrossMin) * 0.5f;
        if (!outline.Span(outline.Centre + across * offset, along, out float start, out float end))
        {
            offset = middle;
            if (!outline.Span(outline.Centre + across * offset, along, out start, out end))
                (start, end) = (-0.5f, 0.5f);
        }
        return new Vector4(angle, offset, start, end);
    }

    private void Update()
    {
        if (front == null)
            return;

        age += Time.deltaTime;
        block.SetFloat(PhaseId, age / Mathf.Max(snapTime, 1e-3f));
        Show(back, 0f);
        Show(front, 1f);
    }

    // Both sheets draw the same loops; _Front picks which halves.
    private void Show(SpriteRenderer sheet, float isFront)
    {
        sheet.color = new Color(1f, 1f, 1f, look.Shown);
        block.SetFloat(FrontId, isFront);
        sheet.SetPropertyBlock(block);
    }

    private SpriteRenderer MakeSheet(string part, int layer, int order, float reach)
    {
        var sheet = new GameObject($"{name} {part}").AddComponent<SpriteRenderer>();
        sheet.transform.SetParent(transform, false);
        sheet.sprite = sprite;
        sheet.sharedMaterial = material;
        sheet.sortingLayerID = layer;
        sheet.sortingOrder = order;
        sheet.color = new Color(1f, 1f, 1f, 0f);
        // Some ships are flipped by a scale of -1.
        sheet.transform.localScale = Vector3.one * 2f * reach / Mathf.Max(Mathf.Abs(transform.lossyScale.x), 1e-4f);
        return sheet;
    }
}
