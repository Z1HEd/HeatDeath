using UnityEngine;

// Shows where a ship blocked a hit (BlockedHitLookEffect): a small piece of its shield lights up there, a sign in front of
// it says that the hit didn't get through (BlockSign.shader), and sparks fly back off it. The piece is on this object's own
// renderer, drawn as the ship's shield is and in its colours, but only around the spot (_PieceAt and _PieceReach in
// ShipShield.shader). It moves with the ship and ends by itself.
[RequireComponent(typeof(SpriteRenderer))]
public class BlockedHitLook : MonoBehaviour
{
    private static readonly int PieceAtId = Shader.PropertyToID("_PieceAt");
    private static readonly int PieceReachId = Shader.PropertyToID("_PieceReach");
    private static readonly int RippleStrengthId = Shader.PropertyToID("_RippleStrength");
    private static readonly int TowardId = Shader.PropertyToID("_Toward");
    private static readonly int SecondsId = Shader.PropertyToID("_Seconds");
    private static readonly int AgeId = Shader.PropertyToID("_Age");

    [SerializeField] private SpriteRenderer sign;
    [Tooltip("A bullet's sparks in the sign's colour (a variant of Sparks), flying out of the ship along their +x.")]
    [SerializeField] private GameObject sparks;
    [Tooltip("Seconds until it's gone.")]
    [SerializeField, Min(0.01f)] private float lasts = 0.45f;
    [Tooltip("How far the piece of shield reaches from the spot, in world units. It draws in as it fades.")]
    [SerializeField, Min(0.01f)] private float pieceReach = 0.46f;

    private SpriteRenderer piece;
    private MaterialPropertyBlock pieceLook, signLook;
    private float texelsPerUnit;
    private float age;

    // On this ship, for a hit that came from this point.
    public void Show(Ship ship, Vector2 from)
    {
        // The core's own renderer is the shield.
        SpriteRenderer shield = ship.CoreModule.GetComponent<SpriteRenderer>();
        transform.SetParent(shield.transform, false);

        // The spot is where the shield's outline faces the hit.
        Vector2 toward = from - (Vector2)shield.transform.position;
        toward = toward.sqrMagnitude > 0.0001f ? toward.normalized : Vector2.up;
        Vector2 towardOnSprite = shield.transform.InverseTransformDirection(toward);
        float edge = new SpriteOutline(shield).Span(Vector2.zero, towardOnSprite, out _, out float end) ? end : 0f;
        sign.transform.position = shield.transform.position + (Vector3)(toward * edge);

        piece = GetComponent<SpriteRenderer>();
        piece.sprite = shield.sprite;
        piece.sharedMaterial = shield.sharedMaterial;
        texelsPerUnit = shield.sprite.pixelsPerUnit / Mathf.Abs(shield.transform.lossyScale.x);
        pieceLook = new MaterialPropertyBlock();
        piece.GetPropertyBlock(pieceLook);
        pieceLook.SetVector(PieceAtId, shield.sprite.pivot + towardOnSprite * (edge * texelsPerUnit));
        pieceLook.SetFloat(RippleStrengthId, 0f);

        signLook = new MaterialPropertyBlock();
        sign.GetPropertyBlock(signLook);
        signLook.SetVector(TowardId, toward);
        Draw();

        // Left behind in the world, as a bullet's are; they end by themselves.
        Instantiate(sparks, sign.transform.position, Quaternion.identity).transform.right = toward;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lasts)
            Destroy(gameObject);
        else
            Draw();
    }

    private void Draw()
    {
        float gone = age / lasts;
        pieceLook.SetFloat(PieceReachId, pieceReach * texelsPerUnit * (1f - 0.35f * gone));
        piece.SetPropertyBlock(pieceLook);
        piece.color = new Color(1f, 1f, 1f, Mathf.Pow(1f - gone, 0.7f));

        signLook.SetFloat(SecondsId, age);
        signLook.SetFloat(AgeId, gone);
        sign.SetPropertyBlock(signLook);
    }
}
