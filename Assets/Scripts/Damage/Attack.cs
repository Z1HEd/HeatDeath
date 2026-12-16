using UnityEngine;

// Anything a target is hit with: a shot, a ram, a blast, a Tesla bolt, reflected damage, a tick of damage over time.
// What it hits with and who sent it are fixed when it's made. Whatever carries it (a projectile, a blast, a chain of
// bolts, an orb) moves it on as it hits: from where it hits now, how many enemies it hit so far, and its share of the
// damage (user: "two of them can just mutate the original shot"). Something that carries it further gets its own copy
// (a blast takes the missile's), so two carriers never change one attack.
public sealed class Attack
{
    // Damage, damage types, knockback, and backstab angle, resolved when it's made (HitterStats.Resolved). Stat
    // modifiers with a hit condition are counted for each hit as it lands (ScalarStat.For).
    public readonly HitterStats Stats;
    // Rolled for every hit; null for none.
    public readonly HitEffects Effects;
    // The module the damage comes from, for statistics and source tags.
    public readonly ModuleDefinition Source;
    // The ship and the weapon that sent it: the weapon is null for rams, blasts, and true damage. Either may be
    // destroyed by the time it lands.
    public readonly Ship Attacker;
    public readonly WeaponModule Weapon;
    // Where it was fired from (distance bonuses), and how fast the attacking ship flew then, against its cruising speed
    // (FiredSlowlyCondition).
    public readonly Vector2 FiredFrom;
    public readonly float FiredSpeed;

    // Moved on by its carrier as it goes. Where its next hit comes from (backstab, the shield ripple): a projectile
    // from where it is, a chain from its last link. Where it was fired from until then.
    public Vector2 From;
    // The enemies it hit so far: pierced, caught in the same blast, or earlier in a chain.
    public int EnemiesHit;
    // The share of its damage it deals, true damage included: a Tesla jump, a ram's closing speed, a clinch.
    public float DamageScale = 1f;

    public Attack(HitterStats stats, HitEffects effects, ModuleDefinition source, Ship attacker, WeaponModule weapon,
        Vector2 firedFrom, float firedSpeed)
    {
        Stats = stats;
        Effects = effects;
        Source = source;
        Attacker = attacker;
        Weapon = weapon;
        FiredFrom = firedFrom;
        FiredSpeed = firedSpeed;
        From = firedFrom;
    }

    // True damage of a fixed amount: no modifier changes it. No knockback, no effects, no weapon. Still credited to its
    // source and attacker (reflection).
    public static Attack TrueDamage(float damage, ModuleDefinition source, Ship attacker, Vector2 from) =>
        new Attack(HitterStats.Typeless(ScalarStat.TrueDamage(Always, damage)), null, source, attacker, null, from, 1f);

    // The same with a percent of the max hull of each target (damage over time, hazard zones).
    public static Attack PercentOfMaxHull(float percent, ModuleDefinition source, Ship attacker, Vector2 from) =>
        new Attack(HitterStats.Typeless(ScalarStat.TrueDamage(MaxHull, percent)), null, source, attacker, null, from,
            1f);

    private static readonly TrueDamageCondition Always = new TrueDamageCondition();
    private static readonly TargetMaxHullCondition MaxHull = new TargetMaxHullCondition();

    // A copy as it stands now, for something that carries it further.
    public Attack Copy() => new Attack(Stats, Effects, Source, Attacker, Weapon, FiredFrom, FiredSpeed)
        { From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale };

    // The same attack fired again from elsewhere, with nothing hit yet: a Ball Lightning orb's strike from where it
    // is, a Shock Field pulse from the ship.
    public Attack FiredAt(Vector2 at) => new Attack(Stats, Effects, Source, Attacker, Weapon, at, FiredSpeed)
        { DamageScale = DamageScale };

    // A copy without on-hit effects: Shock Field's pulses after the first.
    public Attack WithoutEffects() => new Attack(Stats, null, Source, Attacker, Weapon, FiredFrom, FiredSpeed)
        { From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale };

    // Tells the weapon that sent it, if it still exists, what a hit took: it counts kills (Quick Reload, Tesla's
    // Discharge).
    public void ReportHit(IHittable target, in DamageTaken taken)
    {
        if (Weapon != null)
            Weapon.OnHitLanded(target, taken);
    }
}
