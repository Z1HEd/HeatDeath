using System;
using System.Collections.Generic;
using UnityEngine;

// Effects the ship has while the module is installed.
[Serializable]
public class PassiveEffects : ShipModuleFeature
{
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();

    public override void OnStart(ShipModule module) =>
        module.Ship.EffectManager.SetEffects(this, module.Emit(effects));

    public override void OnDestroy(ShipModule module) =>
        module.Ship.EffectManager.ClearEffects(this);
}
