using System.Collections.Generic;
using UnityEngine;

// What a kind of effect does to a ship: Stun, Slow, Exposed, Fire. A StatusEffect puts one on a ship, and says how
// strong it is and how long it lasts. A ship has at most one effect of each kind, whichever weapon put it there
// (EffectManager.AddHitEffect).
[CreateAssetMenu(fileName = "EffectKind", menuName = "HeatDeath/Effect Kind")]
public class EffectKind : ScriptableObject
{
    [Tooltip("What it does while it lasts, its look included, at strength 1: a slow has -1% speed, so strength 50 is " +
             "-50%. They need no durations: the StatusEffect sets how long.")]
    [SerializeReference, SubclassSelector] private List<Effect> effects = new();
    [Tooltip("Seconds after it ends that the ship stays immune to it, so it can't be kept on (stuns, jams). Until " +
             "then only a longer one lands. 0: none.")]
    [SerializeField, Min(0f)] private float immunity;
    [Tooltip("Makes the ship debuffed, for bonuses against debuffed targets (Exploit). Off for marks.")]
    [SerializeField] private bool isDebuff = true;

    public IReadOnlyList<Effect> Effects => effects;
    public float Immunity => immunity;
    public bool IsDebuff => isDebuff;
}
