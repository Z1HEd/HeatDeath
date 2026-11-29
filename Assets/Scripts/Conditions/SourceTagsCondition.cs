using System;
using System.Collections.Generic;
using UnityEngine;

// Hits from a module with one of these tags: Explosive for explosive weapons, ShipCore for rams, Electrical.
[Serializable]
public class SourceTagsCondition : HitCondition
{
    [SerializeField] private List<TagDefinition> tags = new List<TagDefinition>();

    public override bool Holds(in Hit hit, Ship owner) => hit.Payload.Source != null && hit.Payload.Source.MatchesAnyTag(tags);
}
