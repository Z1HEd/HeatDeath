using System.Collections.Generic;
using UnityEngine;

// On a StatusVisual prefab: while the visual is on a ship, a line runs from each of its weapons' fire points
// straight ahead, along the path their next shot takes (the Warden's anchor, the Dreadnought's broadside), so the
// player can sidestep it. It fades with the visual. Its look is the material's (TargetingLaser: a thin laser core
// lit by drifting smoke), so the width includes the glow around the core.
[RequireComponent(typeof(StatusVisual))]
public class TargetingLine : MonoBehaviour
{
    [Tooltip("Only weapons with one of these tags get a line (the aimed shot's weapon, not escorting guns). Empty: " +
             "every weapon.")]
    [SerializeField] private List<TagDefinition> weaponTags = new List<TagDefinition>();
    [SerializeField] private Material material;
    [SerializeField] private Color color = new Color(1f, 0.15f, 0.1f, 0.35f);
    [SerializeField, Min(0.001f)] private float width = 0.2f;
    [Tooltip("How far each line reaches, in world units. Lines run past the screen's edge.")]
    [SerializeField, Min(0f)] private float length = 20f;
    [Tooltip("Sorting order above the weapon it starts at.")]
    [SerializeField] private int sortingOffset = 5;

    private Ship ship;
    private StatusVisual visual;
    private readonly Dictionary<WeaponModule, LineRenderer> lines = new Dictionary<WeaponModule, LineRenderer>();

    private void Start()
    {
        ship = GetComponentInParent<Ship>();
        visual = GetComponent<StatusVisual>();
    }

    private void LateUpdate()
    {
        if (ship == null)
            return;

        foreach (var module in ship.ModuleManager.Modules)
            if (module is WeaponModule weapon && weapon != null && !lines.ContainsKey(weapon) && Marks(weapon))
                lines[weapon] = MakeLine(weapon);

        Color faded = new Color(color.r, color.g, color.b, color.a * visual.Shown);
        foreach (var pair in lines)
        {
            WeaponModule weapon = pair.Key;
            LineRenderer line = pair.Value;
            if (weapon == null || weapon.FirePoint == null)
            {
                line.enabled = false;
                continue;
            }

            Vector3 from = weapon.FirePoint.position;
            Vector3 ahead = (from - weapon.transform.position).normalized;
            line.enabled = true;
            line.SetPosition(0, from);
            line.SetPosition(1, from + ahead * length);
            line.startColor = faded;
            line.endColor = new Color(faded.r, faded.g, faded.b, 0f);
        }
    }

    private bool Marks(WeaponModule weapon) =>
        weaponTags.Count == 0 || (weapon.ModuleDefinition != null && weapon.ModuleDefinition.MatchesAnyTag(weaponTags));

    private LineRenderer MakeLine(WeaponModule weapon)
    {
        var line = new GameObject("TargetingLine").AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.sharedMaterial = material;
        line.startWidth = width;
        line.endWidth = width;
        var sprite = weapon.GetComponent<SpriteRenderer>();
        if (sprite != null)
        {
            line.sortingLayerID = sprite.sortingLayerID;
            line.sortingOrder = sprite.sortingOrder + sortingOffset;
        }
        return line;
    }
}
