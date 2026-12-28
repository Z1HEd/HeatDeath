using UnityEngine;

// What an effect is, for telling two apart: Fire, Nanites, Spiked Chain. Two damage-over-time effects of one kind are
// one effect on a ship, whichever module handed them out: a stronger one replaces the other, anything else extends it
// (Yamato's two Nanite Bombs share one nanite effect; Inferno replaces Ignite when the Laser evolves). Different kinds
// tick side by side, so one module can hand out several. Only damage over time names a kind so far.
[CreateAssetMenu(fileName = "EffectKind", menuName = "HeatDeath/Effect Kind")]
public class EffectKind : ScriptableObject {}
