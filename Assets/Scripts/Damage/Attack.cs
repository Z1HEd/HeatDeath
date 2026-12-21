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
    // How fast the attacking ship flew when it was fired, against its cruising speed (FiredSlowlyCondition).
    public readonly float FiredSpeed;
    // The weapon's range when it was fired, for bonuses measured against it (Point Blank); 0 without a weapon.
    public readonly float FiredRange;

    // How far it has flown, for distance bonuses (user: "count distance traveled"): the stretches before its last
    // bounce, then a straight line from where that stretch began (where it was fired from, or its last bounce).
    public float FlownBefore { get; private set; }
    public Vector2 FlownFrom { get; private set; }

    // Moved on by its carrier as it goes. Where its next hit comes from (backstab, the shield ripple): a projectile
    // from where it is, a chain from its last link. Where it was fired from until then.
    public Vector2 From;
    // The enemies it hit so far: pierced, caught in the same blast, or earlier in a chain.
    public int EnemiesHit;
    // The share of its damage it deals, true damage included: a Tesla jump, a ram's closing speed, a clinch.
    public float DamageScale = 1f;
    // The ship a blast went off at (ExplodeEffect), for damage that's a percent of it (OriginMaxShieldsCondition:
    // Unstable Shields' burst). Null for everything else.
    public IHittable Origin;

    public Attack(HitterStats stats, HitEffects effects, ModuleDefinition source, Ship attacker, WeaponModule weapon,
        Vector2 firedFrom, float firedSpeed)
        : this(stats, effects, source, attacker, weapon, firedFrom, firedSpeed, weapon != null ? weapon.Range : 0f) { }

    // Copies keep the range it was first fired with, even once the weapon is gone.
    private Attack(HitterStats stats, HitEffects effects, ModuleDefinition source, Ship attacker, WeaponModule weapon,
        Vector2 firedFrom, float firedSpeed, float firedRange)
    {
        Stats = stats;
        Effects = effects;
        Source = source;
        Attacker = attacker;
        Weapon = weapon;
        FiredSpeed = firedSpeed;
        FiredRange = firedRange;
        FlownFrom = firedFrom;
        From = firedFrom;
    }

    // How far it flew to this target: everything before its last bounce, then straight from there to the target.
    public float DistanceTo(IHittable target) =>
        FlownBefore + Vector2.Distance(FlownFrom, target.transform.position);

    // A projectile turning here toward another enemy (Ricochet): the stretch it flew so far counts from now on.
    public void Bounce(Vector2 at)
    {
        FlownBefore += Vector2.Distance(FlownFrom, at);
        FlownFrom = at;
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
    public Attack Copy() => new Attack(Stats, Effects, Source, Attacker, Weapon, FlownFrom, FiredSpeed, FiredRange)
        { FlownBefore = FlownBefore, From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale, Origin = Origin };

    // The same attack fired again from elsewhere, with nothing hit or flown yet: a Ball Lightning orb's strike from
    // where it is, a Shock Field pulse from the ship.
    public Attack FiredAt(Vector2 at) => new Attack(Stats, Effects, Source, Attacker, Weapon, at, FiredSpeed,
        FiredRange) { DamageScale = DamageScale };

    // A copy without on-hit effects: Shock Field's pulses after the first.
    public Attack WithoutEffects() => new Attack(Stats, null, Source, Attacker, Weapon, FlownFrom, FiredSpeed,
        FiredRange) { FlownBefore = FlownBefore, From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale };

    // Tells the weapon that sent it, if it still exists, what a hit took: it counts kills (Quick Reload, Tesla's
    // Discharge).
    public void ReportHit(IHittable target, in DamageTaken taken)
    {
        if (Weapon != null)
            Weapon.OnHitLanded(target, taken);
    }
}
