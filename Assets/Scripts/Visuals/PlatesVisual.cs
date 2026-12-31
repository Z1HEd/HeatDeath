using UnityEngine;

// On a StatusVisual prefab: a plate around the ship for each effect that shows the look (Scrap Plating's), drawn by
// ScrapPlates.shader. A new one is built, and one that's gone breaks, so the prefab's Fade Time has to last as long as
// breaking does. This keeps when each happened; the shader does the rest.
public class PlatesVisual : MonoBehaviour
{
    private static readonly int[] PlateIds = { Shader.PropertyToID("_Plate0"), Shader.PropertyToID("_Plate1") };

    [SerializeField] private Material material;
    [Tooltip("A 1-unit sprite to draw the material on (the circle).")]
    [SerializeField] private Sprite sprite;
    [Tooltip("Width of the drawn area in units: room for the pieces to fly in.")]
    [SerializeField] private float size = 3.4f;
    [SerializeField] private string sortingLayer = "Turrets";
    [SerializeField] private int sortingOrder = 10;

    private StatusVisual look;
    private SpriteRenderer sheet;
    private MaterialPropertyBlock block;
    // Each plate as the shader takes it: seconds since it was built and since it broke, each below 0 for not yet, and
    // its random number.
    private readonly Vector4[] plates = new Vector4[PlateIds.Length];

    private void Start()
    {
        look = GetComponent<StatusVisual>();
        block = new MaterialPropertyBlock();
        for (int i = 0; i < plates.Length; i++)
            plates[i] = new Vector4(-1f, -1f, 0f, 0f);

        sheet = new GameObject(name).AddComponent<SpriteRenderer>();
        sheet.transform.SetParent(transform, false);
        sheet.transform.localScale = Vector3.one * size;
        sheet.sprite = sprite;
        sheet.sharedMaterial = material;
        sheet.sortingLayerName = sortingLayer;
        sheet.sortingOrder = sortingOrder;
    }

    private void Update()
    {
        for (int i = 0; i < plates.Length; i++)
        {
            bool wanted = i < look.Times, whole = plates[i].x >= 0f && plates[i].y < 0f;
            if (wanted && !whole)
                plates[i] = new Vector4(0f, -1f, Random.value, 0f);
            else if (!wanted && whole)
                plates[i].y = 0f;
            else
            {
                if (plates[i].x >= 0f)
                    plates[i].x += Time.deltaTime;
                if (plates[i].y >= 0f)
                    plates[i].y += Time.deltaTime;
            }
            block.SetVector(PlateIds[i], plates[i]);
        }
        sheet.SetPropertyBlock(block);
    }
}
