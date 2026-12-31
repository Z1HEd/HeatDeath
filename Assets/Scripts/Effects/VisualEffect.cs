using System;
using UnityEngine;

// Shows a look on the ship while it's there, and does nothing else: a stun's sparks, a slow's smoke, a buff's thruster
// colour. Gameplay effects carry no looks: a kind of debuff lists one next to them (EffectKind), and a buff lists one
// with the same duration. Effects with the same prefab share one instance of it.
[Serializable]
public class VisualEffect : Effect
{
    [SerializeField] private StatusVisual prefab;
    [Tooltip("Optional. Ends the look for good once this holds, or once the module that handed it out is gone: Phase " +
             "Walker's cut on an enemy, when the ship's phase ends. Not for a look in an EffectKind, which ends with " +
             "its kind.")]
    [SerializeReference, SubclassSelector] private ShipCondition until;
    [Tooltip("As an on-hit effect, it lands through purple shields too.")]
    [SerializeField] private bool alwaysLands;

    [NonSerialized] private ModuleBase module;
    [NonSerialized] private Ship ship;

    public override bool AlwaysLands => alwaysLands;

    public override void OnEmittedBy(ModuleBase giver) => module = giver;

    public override void ApplyToShip(Ship target) => ship = target;

    public override bool Update(float delta) => base.Update(delta) && !HasEnded;

    private bool HasEnded => until != null && (module == null || until.Holds(ship, module));

    public override void ApplyToAppearance(ShipAppearance appearance) => appearance.Show(prefab, this);
}
