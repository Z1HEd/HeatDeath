using System;
using System.Collections.Generic;
using UnityEngine;

// Changes the route the homing projectiles of the guns it targets take (Flank Seekers: around, to hit from behind).
[Serializable]
public class ProjectileRouteEffect : Effect
{
    [SerializeField] private List<TagDefinition> targetTags = new List<TagDefinition>();
    [SerializeReference, SubclassSelector] private ProjectileRoute route;

    public override bool IsApplicableTo(ModuleDefinition definition) =>
        definition != null && definition.MatchesAnyTag(targetTags);

    public override void ApplyToModule(ModuleBase module)
    {
        if (module is ProjectileModule gun)
            gun.Route = route;
    }
}
