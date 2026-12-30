using UnityEngine;

// A line linking two ships, or a point and a ship: flung, its head flies to the ship, its tail follows, and it's gone
// as the tail arrives. A held one keeps its tail where it started and pulls taut once its head arrives, spanning the
// two until it's dropped, then fades; each Tug bows it out briefly. What it looks like is its material's: a length of
// chain (ChainLine.shader) for Chain Grappler's rams, jumps, tethers, and Chain Field, or a stream of light threads
// (StreamLine.shader) for Payback's hits. The material gets the line's _Length, _Width, and _Direction, how much of its
// flight wave is left (_Travel), its bow (_Bow), how much of the flight has passed since its head arrived (_Landed), how
// far it's drawn past its head (_Past), and a _Seed of its own.
public class LinkLine : MonoBehaviour
{
    private static readonly int LengthId = Shader.PropertyToID("_Length");
    private static readonly int WidthId = Shader.PropertyToID("_Width");
    private static readonly int DirectionId = Shader.PropertyToID("_Direction");
    private static readonly int TravelId = Shader.PropertyToID("_Travel");
    private static readonly int BowId = Shader.PropertyToID("_Bow");
    private static readonly int LandedId = Shader.PropertyToID("_Landed");
    private static readonly int PastId = Shader.PropertyToID("_Past");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");

    [SerializeField] private Material material;
    [Tooltip("World units: the look's width plus room for its wave.")]
    [SerializeField, Min(0.01f)] private float width = 0.24f;
    [Tooltip("World units the line is drawn past its head, for a look that shows something where it lands (a flash).")]
    [SerializeField, Min(0f)] private float past;
    [Tooltip("Seconds until the tail arrives.")]
    [SerializeField, Min(0.01f)] private float flightTime = 0.3f;
    [Tooltip("Share of the flight the head takes to arrive. The tail leaves as late, so it arrives at the end.")]
    [SerializeField, Range(0.1f, 1f)] private float headShare = 0.5f;
    [Tooltip("Seconds a held line's flight wave takes to die down once its head arrives.")]
    [SerializeField, Min(0.01f)] private float settleTime = 0.15f;
    [Tooltip("World units a held line bows out when tugged; keep it within the width's room for the wave.")]
    [SerializeField, Min(0f)] private float tugBow = 0.05f;
    [Tooltip("Seconds a tug's swing takes to die down.")]
    [SerializeField, Min(0.01f)] private float tugTime = 0.4f;
    [Tooltip("Swings per second after a tug.")]
    [SerializeField, Min(0f)] private float tugRate = 5f;
    [Tooltip("Seconds a held line takes to fade once dropped.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.2f;
    [SerializeField] private string sortingLayer = "Shields";
    [SerializeField] private int sortingOrder = 10;

    private LineRenderer line;
    private MaterialPropertyBlock block;
    private Vector3 from, to;
    private Transform source, target;
    private float age;
    private bool held;
    private float droppedFor = -1f;
    private float sinceTug = float.PositiveInfinity;

    // Seconds until the head reaches the ship.
    public float HeadTime => flightTime * headShare;

    // A held line jerks: it bows out between the ships and swings back straight.
    public void Tug() => sinceTug = 0f;

    public void Launch(Vector2 start, Transform end)
    {
        from = start;
        target = end;
        to = end.position;
    }

    // From a ship, following it while it lives.
    public void Launch(Transform start, Transform end)
    {
        source = start;
        Launch(start.position, end);
    }

    // From a ship to a ship, staying between them until Drop.
    public void Hold(Transform start, Transform end)
    {
        held = true;
        Launch(start, end);
    }

    public void Drop()
    {
        if (droppedFor < 0f)
            droppedFor = 0f;
    }

    private void Awake()
    {
        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.sharedMaterial = material;
        line.startWidth = width;
        line.endWidth = width;
        line.textureMode = LineTextureMode.Stretch;
        line.sortingLayerID = SortingLayer.NameToID(sortingLayer);
        line.sortingOrder = sortingOrder;
        line.enabled = false;
        block = new MaterialPropertyBlock();
        block.SetFloat(PastId, past);
        block.SetFloat(SeedId, Random.value);
    }

    private void Update()
    {
        age += Time.deltaTime;
        sinceTug += Time.deltaTime;
        float flight = age / flightTime;
        float alpha = 1f;
        if (droppedFor >= 0f)
        {
            droppedFor += Time.deltaTime;
            alpha = 1f - droppedFor / fadeTime;
        }
        if ((!held && flight >= 1f) || alpha <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        // Follows the ships while they live; a dead one leaves its last spot.
        if (source != null)
            from = source.position;
        if (target != null)
            to = target.position;

        Vector3 tail = held ? from : Vector3.Lerp(from, to, Ease((flight - (1f - headShare)) / headShare));
        Vector3 head = Vector3.Lerp(from, to, Ease(flight / headShare));
        Vector3 along = head - tail;
        Vector3 direction = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.up;
        line.enabled = true;
        line.SetPosition(0, tail);
        line.SetPosition(1, head + direction * past);
        Color tint = new Color(1f, 1f, 1f, alpha);
        line.startColor = tint;
        line.endColor = tint;

        block.SetFloat(LengthId, along.magnitude + past);
        block.SetFloat(WidthId, width);
        block.SetVector(DirectionId, direction);
        block.SetFloat(LandedId, Mathf.InverseLerp(headShare, 1f, flight));
        block.SetFloat(TravelId, held ? 1f - Mathf.Clamp01((age - HeadTime) / settleTime) : 1f);
        block.SetFloat(BowId, Bow());
        line.SetPropertyBlock(block);
    }

    // Swings from straight, dying down over tugTime.
    private float Bow()
    {
        if (sinceTug >= tugTime)
            return 0f;
        float left = 1f - sinceTug / tugTime;
        return tugBow * left * left * Mathf.Sin(2f * Mathf.PI * tugRate * sinceTug);
    }

    // Fast at first, slowing as it arrives.
    private static float Ease(float share)
    {
        share = Mathf.Clamp01(share);
        return 1f - (1f - share) * (1f - share);
    }
}
