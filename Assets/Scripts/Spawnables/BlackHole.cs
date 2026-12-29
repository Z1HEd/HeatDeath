using System.Linq;
using UnityEngine;

// The Black Hole missile's hole (ProjectileBlackHole). It pulls the enemies within its reach toward its centre, harder
// the closer they are. When its time is up it falls in on itself and goes off in the missile's own blast.
// The pull is the missile's knockback, so whatever raises or resists knockback counts. Every size follows the blast's.
public class BlackHole : MonoBehaviour
{
    // How long it takes to open and to fall in, and how long the look of its blast lasts, in seconds.
    private const float OpenTime = 0.18f, CollapseTime = 0.24f, BlastTime = 0.7f;
    private static readonly int AgeId = Shader.PropertyToID("_Age"), OpenId = Shader.PropertyToID("_Open"),
        FallId = Shader.PropertyToID("_Fall"), BlastId = Shader.PropertyToID("_Blast"),
        SeedId = Shader.PropertyToID("_Seed");

    [Tooltip("How far it pulls, as a share of the blast's radius. The look is drawn for 2.")]
    [SerializeField] private float reachOfBlast = 2f;
    [Tooltip("The pull at the edge of its reach: the speed it gives a ship each second, times the missile's " +
             "knockback. Twice as strong at half the distance.")]
    [SerializeField] private float pull = 2.5f;
    [Tooltip("The pull eases off this close to the centre, as a share of the blast's radius, so ships settle there. " +
             "The look's disc ends here.")]
    [SerializeField] private float discOfBlast = 0.567f;
    [Tooltip("Goes off once it has fallen in, with the missile's attack. The hole draws the blast itself, so this one " +
             "needs no picture.")]
    [SerializeField] private Explosion blastPrefab;

    private Attack shot;
    private float duration, blastDiameter, reach, disc, age;
    private int detectLayer;
    private bool collapsed;
    private SpriteRenderer picture;
    private MaterialPropertyBlock look;

    // shot: the missile's attack. duration: how long it stays open.
    public void Initialize(Attack shot, float duration, float blastDiameter, int detectLayer)
    {
        this.shot = shot.Copy();
        this.duration = duration;
        this.blastDiameter = blastDiameter;
        this.detectLayer = detectLayer;
        reach = blastDiameter / 2f * reachOfBlast;
        disc = blastDiameter / 2f * discOfBlast;

        // The shader takes every size from the sprite's: it's as wide as the pull.
        transform.localScale = Vector3.one * reach * 2f;
        picture = GetComponent<SpriteRenderer>();
        look = new MaterialPropertyBlock();
        picture.GetPropertyBlock(look);
        // Tilts the disc and changes its gas and the streaks, so no two holes look alike.
        look.SetFloat(SeedId, Random.value);
    }

    private void FixedUpdate()
    {
        if (collapsed)
            return;
        // The missile's detect layer is two above the layer of the ships it hits, as for explosions. Each ship once,
        // however many colliders it has.
        var ships = Physics2D.OverlapCircleAll(transform.position, reach, 1 << (detectLayer - 2))
            .Select(found => found.GetComponent<Ship>()).Where(found => found != null).Distinct();
        foreach (Ship ship in ships)
            Pull(ship);
    }

    private void Pull(Ship ship)
    {
        Vector2 toCentre = transform.position - ship.transform.position;
        float distance = toCentre.magnitude;
        if (distance < 0.01f)
            return;
        // Reach ÷ distance outside the disc, falling to nothing at the centre inside it.
        float strength = pull * reach * distance / Mathf.Max(distance * distance, disc * disc);
        ship.ApplyKnockback(toCentre / distance * (strength * Time.fixedDeltaTime), shot.Stats.Knockback.For(shot, ship));
    }

    private void Update()
    {
        age += Time.deltaTime;
        float sinceEnd = age - duration;
        if (!collapsed && sinceEnd >= CollapseTime)
        {
            collapsed = true;
            Instantiate(blastPrefab, transform.position, Quaternion.identity)
                .Initialize(shot, blastDiameter, detectLayer);
        }
        if (sinceEnd >= CollapseTime + BlastTime)
        {
            Destroy(gameObject);
            return;
        }

        float closed = 1f - Mathf.Clamp01(age / OpenTime), fallen = Mathf.Clamp01(sinceEnd / CollapseTime);
        look.SetFloat(AgeId, age);
        look.SetFloat(OpenId, 1f - closed * closed);
        look.SetFloat(FallId, fallen * fallen);
        look.SetFloat(BlastId, sinceEnd - CollapseTime);
        picture.SetPropertyBlock(look);
    }
}
