using System;
using UnityEngine;

// While it's on, the damage of every hit waits and lands later, straight on the hull (Numbing Rage, for as long as the
// rage lasts). The rest of a hit, its on-hit effects and its push, lands at once.
[Serializable]
public class DelayDamageEffect : Effect
{
    [Tooltip("Seconds each hit's damage waits. Ticks of damage over time wait too.")]
    [SerializeField, Min(0f)] private float seconds = 5f;

    [NonSerialized] private Ship ship;

    public override void ApplyToShip(Ship target) => ship = target;

    // Asked by the ship as damage is about to land; true when it waits instead. Damage that waited already lands now,
    // and an invincible ship takes none anyway.
    public bool TryDelay(Attack attack)
    {
        if (attack.Delayed || ship.CoreModule.Invincible || attack.Stats.Damage.For(attack, ship) <= 0f)
            return false;

        var hit = new DelayedDamageEffect(attack.Later(), seconds);
        // Its own owner, so each hit waits on its own, even after the rage.
        ship.EffectManager.SetEffects(hit, new[] { hit });
        return true;
    }
}

// The damage of one hit, waiting to land: its duration is the wait, and the ship takes it when that runs out. This
// ship's own numbers (damage taken, resistances, invincibility) count as they are then, as for any hit.
[Serializable, HideInTypeMenu]
public class DelayedDamageEffect : Effect
{
    private readonly Attack attack;
    private Ship ship;

    public DelayedDamageEffect(Attack attack, float seconds)
    {
        this.attack = attack;
        duration = new ResourceStat(StatType.Duration, seconds, 0f);
    }

    // What it would take from the hull right now, for the hull bar. Without reductions that depend on the hit (Blast
    // Plating), which count when it lands.
    public float Damage
    {
        get
        {
            float damage = attack.Stats.Damage.For(attack, ship, out float trueDamage)
                           * Mathf.Max(0f, attack.Stats.HullDamage.For(attack, ship))
                           * ship.CoreModule.Resolve(StatType.DamageTakenMultiplier, 1f)
                           * ship.CoreModule.Resolve(StatType.HullDamageTaken, 1f);
            return (damage + trueDamage) * attack.DamageScale;
        }
    }

    public void Cut(float percent) => attack.DamageScale *= 1f - Mathf.Clamp01(percent / 100f);

    public override void ApplyToShip(Ship target) => ship = target;

    public override bool Update(float delta)
    {
        bool waiting = base.Update(delta);
        if (!waiting)
            ship.TakeHit(attack);
        return waiting;
    }
}
