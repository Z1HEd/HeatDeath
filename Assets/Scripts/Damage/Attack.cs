using UnityEngine;

// Anything a target is hit with: a shot, a ram, a blast, a Tesla bolt, reflected damage, a tick of damage over time.
// What it hits with and who sent it are fixed when it's made. Whatever carries it (a projectile, a blast, a chain of
// bolts, an orb) moves it on as it hits: from where it hits now, how many enemies it hit so far, and its share of the
// damage (user: "two of them can just mutate the original shot"). Something that carries it further gets its own copy
// (a blast takes the missile's), so two carriers never change one attack.
public sealed class Attack
{
    // Damage, damage types, knockback, and backstab angle, resolved when it's made (HitterStats.Resolved), with what's
    // known then worked out (HitterStats.FiredBy: the attacker's max hull, how fast it flew). Stat modifiers that need
    // the target are counted for each hit as it lands (ScalarStat.For).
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
    public readonly IHittable Origin;
    // Damage that lingers on a target rather than one blow (damage over time, hazard zones), set when it's made: it
    // isn't a hit (Ship.TakeHit), comes from nowhere (PositionCondition), and a hit block (Backlash) lets it through
    // without being used up.
    public bool Lingering;
    // A hit whose damage waited and lands now (Later): hit blocks let it through, and it never waits again.
    public bool Delayed { get; private set; }
    // Whether it also hits the other side's shots, destroying them (ProjectileDestructible; Flak), set when it's made.
    public bool HitsShots;

    public Attack(HitterStats stats, HitEffects effects, ModuleDefinition source, Ship attacker, WeaponModule weapon,
        Vector2 firedFrom, float firedSpeed, IHittable origin = null)
        : this(stats, effects, source, attacker, weapon, firedFrom, firedSpeed, weapon != null ? weapon.Range : 0f,
            origin) { }

    // Copies keep the range it was first fired with, even once the weapon is gone.
    private Attack(HitterStats stats, HitEffects effects, ModuleDefinition source, Ship attacker, WeaponModule weapon,
        Vector2 firedFrom, float firedSpeed, float firedRange, IHittable origin)
    {
        Effects = effects;
        Source = source;
        Attacker = attacker;
        Weapon = weapon;
        FiredSpeed = firedSpeed;
        FiredRange = firedRange;
        Origin = origin;
        FlownFrom = firedFrom;
        From = firedFrom;
        // Last, since it reads the attack as fired. Copies get stats worked out already, so they stay the same.
        Stats = stats.FiredBy(this);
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
        new Attack(HitterStats.Typeless(ScalarStat.TrueDamage(damage)), null, source, attacker, null, from, 1f);

    // A hit of a module with nothing but the damage its modifiers give: a tether's pull, a chain's jump (Hard Pull,
    // Whiplash). No push, no effects. Null while they give none, so nothing lands without the upgrade.
    public static Attack FromBonuses(ModuleBase module, Vector2 from)
    {
        var attack = new Attack(new HitterStats(0f, 0f).ResolvedUnder(module.Modifiers), null,
            module.ModuleDefinition, module.Ship, null, from, 1f);
        return attack.Stats.Damage.CurrentValue > 0f ? attack : null;
    }

    // What lingering damage (damage over time, a hazard zone) ticks with: its stats as resolved for it, credited to
    // the module that handed it out, and to the weapon if it's one, so its kills count. Each tick deals a tick's share
    // of the damage per second (DamageOverTimeEffect.TickInterval), which its carrier sets. A zone may also put effects
    // on what it ticks on.
    public static Attack ForTicks(HitterStats stats, ModuleBase module, HitEffects effects = null) =>
        new Attack(stats, effects, module.ModuleDefinition, module.Ship, module as WeaponModule,
            module.transform.position, 1f) { DamageScale = DamageOverTimeEffect.TickInterval, Lingering = true };

    // A copy as it stands now, for something that carries it further.
    public Attack Copy() => new Attack(Stats, Effects, Source, Attacker, Weapon, FlownFrom, FiredSpeed, FiredRange,
        Origin)
        {
            FlownBefore = FlownBefore, From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale,
            Lingering = Lingering, HitsShots = HitsShots
        };

    // The damage of this hit, for landing later (DelayDamageEffect): past shields, and without its on-hit effects, which
    // land with the hit itself.
    public Attack Later() => new Attack(Stats.PastShields(), null, Source, Attacker, Weapon, FlownFrom, FiredSpeed,
        FiredRange, Origin)
        {
            FlownBefore = FlownBefore, From = From, EnemiesHit = EnemiesHit, DamageScale = DamageScale,
            Lingering = Lingering, Delayed = true
        };

    // The same attack fired again from elsewhere, with nothing hit or flown yet: Shock Field's blast from the ship.
    public Attack FiredAt(Vector2 at) => new Attack(Stats, Effects, Source, Attacker, Weapon, at, FiredSpeed,
        FiredRange, Origin) { DamageScale = DamageScale, Lingering = Lingering, HitsShots = HitsShots };

    // Tells the weapon that sent it, if it still exists, what a hit took: it counts hits (Energy Return) and kills
    // (Quick Reload).
    public void ReportHit(IHittable target, in DamageTaken taken)
    {
        if (Weapon == null)
            return;
        if (!Lingering && taken.Shields + taken.Hull > 0f)
            Weapon.RecordEvent(ModuleEvent.Hit);
        Weapon.OnHitLanded(target, taken);
    }
}
