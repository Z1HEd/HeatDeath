using UnityEngine;

// On a StatusVisual prefab: multiplies the colour of the ship's hull and weapons while the look is on the ship, fading
// in and out with it. Tints from several looks multiply together (ShipAppearance).
[RequireComponent(typeof(StatusVisual))]
public class HullTint : MonoBehaviour
{
    [SerializeField] private Color color = Color.white;

    private StatusVisual visual;
    private Ship ship;
    private float appliedFade = -1f;

    // The tint at the look's fade: none while it's hidden.
    public Color Current => Color.Lerp(Color.white, color, visual.Shown);

    private void Start()
    {
        visual = GetComponent<StatusVisual>();
        ship = GetComponentInParent<Ship>();
        if (ship != null)
            ship.Appearance.AddTint(this);
    }

    // The ship's tint is set again only while this one fades.
    private void Update()
    {
        if (ship == null || visual.Shown == appliedFade)
            return;
        appliedFade = visual.Shown;
        ship.Appearance.ApplyTints();
    }

    private void OnDestroy()
    {
        if (ship != null)
            ship.Appearance.RemoveTint(this);
    }
}
