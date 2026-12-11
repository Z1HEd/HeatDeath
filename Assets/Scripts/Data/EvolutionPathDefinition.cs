using UnityEngine;

// One way a module can evolve, listed on the module's definition. Its pool is the evolution upgrades that point at it.
[CreateAssetMenu(fileName = "EvolutionPath", menuName = "HeatDeath/Evolution Path")]
public class EvolutionPathDefinition : ScriptableObject
{
    [SerializeField] private string displayName;
    [SerializeField, TextArea(2, 4)] private string description;
    [Tooltip("The evolved version. A weapon's or ship module's replaces the module and keeps its definition, so slotted " +
             "upgrades still apply. A core's is a whole player ship, with its extra hull and new mechanic built in: " +
             "the ship is rebuilt from it, keeping its build.")]
    [SerializeField] private GameObject evolvedPrefab;

    public string DisplayName => displayName;
    public string Description => description;
    public GameObject EvolvedPrefab => evolvedPrefab;
    // A core's path: its evolved prefab is a ship.
    public bool EvolvesShip => evolvedPrefab != null && evolvedPrefab.GetComponent<Ship>() != null;
}
