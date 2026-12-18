# Balance targets

Source of truth for run pacing, enemy scaling, and power budgets. Values marked *tunable* are inspector fields; change them in playtesting and update this file. Weapon values and upgrades are a first pass sized on paper, until block F's playtests measure them.

The rules here are general guidelines. A module's specific design decisions take precedence over them (user).

## Difficulty goals

- All 5 sectors have the same base difficulty and the same base scrap. They come in random order, so a sector must never doom a run by being first.
- Sector 1 (whichever it is): easy. Losing should be hard even with a bad build, so late-scaling builds can gain momentum.
- Sector 2: a bit more challenge. Filters out the worst builds.
- Sector 3: the first big test of the build. Bad builds fail here.
- Sector 4: a steady step up from sector 3, not a jump.
- Sector 5: the final challenge. Clearing it needs a good build and decent skill.
- Endless: not an immediate death. Difficulty rises steadily until upgrades can't keep up. A high score should feel like an achievement.

The curve comes from three levers together: upgrade frequency (level curve), upgrade power (budgets below), and enemy scaling.

## Run structure

- 5 sectors, shuffled, each played once. Then endless mode, where sectors repeat.
- Scaling follows **how many sectors have been played**, never which sector it is.
- Each sector has **8-10 short waves**. The last wave is the boss wave. Planned (user, 2026-12-11): exactly 10 in every sector, so the boss is wave 10 and sectors start at round numbers; each has 9 today (`Docs/Plans/ModulesAndBalance/F-tuning.md` → "Difficulty ramp").
- Run progress `p` = sectors completed + (index of the wave about to start ÷ number of waves in the current sector). It rises at every wave.

## Levels and scrap

"Scrap" is the in-game name for XP.

- Level cost: `round(20 + 1.2 × (level − 1))`. Level 1→2 costs 20, level 21 costs 44, level 78 costs 112. *Tunable.*
- Base scrap per sector: **600** (75 per wave at 8 waves, 60 at 10).
- Enemy scrap reward: base reward × `(1 + 0.3 × p)`. *Tunable.*
- The player's ShipCore `XPGain` stat (base 1) multiplies all scrap gained. Scrap-gain upgrades and ship modules raise it.

| Sector | Level-ups, no boost | Level-ups, +25% scrap | Level at sector end |
|---|---|---|---|
| 1 | 21 | 24 | 22 |
| 2 | 15 | 18 | 37 |
| 3 | 15 | 16 | 52 |
| 4 | 13 | 15 | 65 |
| 5 | 14 | 15 | 79 |
| Endless | ~13 | ~15 | |

## Module drafts

- Weapons: run start, then levels **10, 30, 45**.
- Ship modules: levels **5, 20, 35, 50**.
- A level in either list gives a module draft instead of an upgrade draft. If a module draft has no candidates, it becomes an upgrade draft.

Where they land in an 8-wave sector without scrap boosts:

| Level | Draft | Sector, wave |
|---|---|---|
| 5 | Ship module 1 | 1, wave 2 |
| 10 | Weapon 2 | 1, wave 3 |
| 20 | Ship module 2 | 1, wave 8 (boss) |
| 30 | Weapon 3 | 2, wave 4 |
| 35 | Ship module 3 | 2, wave 7 |
| 45 | Weapon 4 | 3, wave 4 |
| 50 | Ship module 4 | 3, wave 7 |

## Enemy scaling

- One multiplier `M(p)` applies to enemy health, shields, shield regen, weapon damage, and ramming damage, through `EnemySpawnController.enemyScalerEffects`. Health and damage scale together, so felt pressure grows roughly with M².
- Keys at sector starts: `1, 3.5, 9, 20, 30, 42` (sectors 1-6). Between keys, M grows geometrically: `M = key[i] × (key[i+1] / key[i])^(p − i)`. *Tunable.*
- Past the last key, M grows ×**1.3** per sector: `M = 42 × 1.3^(p − 5)`. *Tunable.*
- M is computed once per wave, when the wave starts.
- Planned (user idea): step-like scaling, part of the climb within a sector and a jump at the sector change. See "Content ideas".

| Sector | Start | 25% | 50% | 75% | Boss wave of 8 |
|---|---|---|---|---|---|
| 1 | 1.0 | 1.4 | 1.9 | 2.6 | 3.0 |
| 2 | 3.5 | 4.4 | 5.6 | 7.1 | 8.0 |
| 3 | 9.0 | 11.0 | 13.4 | 16.4 | 18.1 |
| 4 | 20.0 | 22.1 | 24.5 | 27.1 | 28.5 |
| 5 | 30.0 | 32.6 | 35.5 | 38.6 | 40.3 |
| Endless 1 | 42.0 | 44.8 | 47.9 | 51.1 | 52.8 |
| Endless 2 | 54.6 | 58.3 | 62.3 | 66.5 | 68.7 |

## Expected difficulty

D = the wave's M ÷ the player's power entering that wave. Power = √(offense × defense), where offense sums the weapon modules and defense sums the ShipCore and ship modules. 1.0 is a fresh ship on sector 1 wave 1. The table shows each sector's hardest wave, simulated with 8 waves per sector; 5 or 10 waves change it by under 0.1.

| Sector | Worst build | Bad | Average | Good |
|---|---|---|---|---|
| 1 | 1.22 | 1.06 | 1.00 | 1.00 |
| 2 | 1.81 | 1.53 | 0.70 | 0.63 |
| 3 | 3.04 | 2.53 | 1.05 | 0.93 |
| 4 | 4.28 | 3.38 | 1.23 | 1.12 |
| 5 | 5.40 | 4.07 | 1.38 | 1.27 |
| Endless 1 | 6.24 | 4.49 | 1.47 | 1.36 |
| Endless 2 | 7.15 | 4.94 | 1.59 | 1.48 |
| Endless 3 | 8.26 | 5.51 | 1.77 | 1.62 |

Model behind it (rebuild it if the structure below changes): each level-up is drafted per upgrade with the old stack/new/free draft rule, before the current rule below. Each module has 12 base upgrades (6 Common, 3 Rare, 2 Epic, 1 Legendary), a 4-upgrade evolution pool, and 1 infinite upgrade. Each weapon or ship module at base is worth about as much as the bare ShipCore. Builds: worst = random picks realizing 40% of nominal power; bad = random, 70%; average = takes the highest rarity, 100%; good = keeps offense and defense even and finishes modules it started, 130%, with +25% scrap from level 8. Averaged over 200 runs. Absolute values depend on how much rarity and synergy pay off, so the keys stay tunable. The table predates two decisions: the ShipCore has no infinite upgrade, and first-pass pools hold only 3-4 base upgrades per module. Treat it as approximate, especially the endless rows, until the model is rerun.

## Module structure

Implemented in block C. Evolving upgrades and core evolution came in block F.

- **9 modules:** 4 drafted weapons (first at run start), 4 drafted ship modules (first at level 5), and the ship-specific **ShipCore**, shown to the player as "Core".
- **Ship modules** cover survival, mobility, and economy. Most are passive; some add a buff that triggers on its own, such as invisibility on taking damage or a rage mode after several quick kills. The player never activates them: the ship's ability stays the only active control. They aren't weapons, though a module may deal incidental damage, such as reflection or a burst on hit. That damage, like a triggered buff that raises offense, counts on the defense side, so offense stays the weapons' share. The draft wants a pool of about 8 ship modules for 4 slots, as weapons have 7 for 4, and at least 6 so the 4th draft still offers 3. The count is the length of the ship-module draft-level list. A health or shield bonus is optional, up to each module's design. Some modules are purely utility (economy, for example, costs only the slot it takes), some are situational, and their value comes from that.
- **ShipCore** is everything the base ship comes with (hull, thruster, ability, and any ship part added later) as one module: one set of slots and one share of draft rolls. It follows the same slot rules. Each player ship has its own core definition; today its pool holds upgrades shared by every ship plus upgrades for that ship alone.
  - **Core upgrades improve what's specific to the ship** (user, 2026-12-02: "I really don't want plain scaling upgrades as ship core upgrades (+5% hull or something)"). The core defines the ship's identity; it isn't a plain stat booster. Flash: its ability, or its speed. Thunder: its ability. Reaper: its ability even more, since it relies on it most. Yamato: support for its weapons (Volley Fire, under "Content ideas"). Bulwark: its ability or its durability.
  - **A cheat-death Legendary per ship, each with its own gimmick from its ability** (user, 2026-12-09): it survives a lethal hit and then does what its ability does. Bulwark: left at 1 hull, Flawless Defence starts (Unbreakable). Thunder: a map-wide EMP that also deletes enemy projectiles, plus 0.5 s of invincibility just in case. To keep each ship's upgrades distinct, each core pool needs at least a couple of other Legendaries as well. Built in F2 as a trigger on lethal hits (`TriggerEffect`): the save only leaves the ship at 1 hull (user: "its only supposed to, well, cheat death - ignore a killing blow"), and the gimmick is the effects it hands out (Bulwark: start the ability; Thunder: an EMP blast and 0.5 s of invincibility). Nothing deletes projectiles yet (Thunder's).
  - **Upgrades shared by every ship** ideally go: most are too plain (user, 2026-12-08). They aren't banned: a shared upgrade that allows unusual builds is welcome.
  - **Core evolution** (moved into block F, user, 2026-12-02; designed 2026-12-08, built in F2): 1-3 paths per ship, like ship modules. An evolved ship has about ×1.5 its base hull and shields, plus a new mechanic on its ability (or its thruster, for a speed path) that keeps its path distinct. It keeps the base ship's sprite for now; evolved sprites are optional, for later. A core's path is an evolved ship prefab, a full copy of the base ship with its extra hull and new mechanic built in, like an evolved weapon; evolving rebuilds the player ship from it, keeping its weapons, ship modules and upgrades (user, 2026-12-09: "as it was planned all along. it is a bit of work but its a good reliable system"). The new ship keeps the shares of hull and shields left and the ability's cooldown left; an ability in use ends and starts recharging, and everything else (debuffs, buffs, trigger cooldowns, reloads) starts fresh (user, 2026-12-09: "Essentials"). Bulwark (+115 hull each): Juggernaut (while invincible, every ram recharges the burst at once and stuns for 0.5 s; user, 2026-12-09: the first version, a burst recharging twice as fast, was "too little of a change") and Fortress (invincibility 25% longer, 7.5 s, anchored in place with weapons firing 50% faster and reaching 30% farther; user, 2026-12-09: 50% longer "feels too long", so part of it became range). The other ships' paths come with their cores.
  - **Infinite upgrade:** usually none. A ship whose base has a relevant stat that needs endless scaling may get one; add it only where it makes sense (user, 2026-12-08).
- **Slots:** 3 before evolution. Filling them with Commons takes 12 picks and gives ×2.5 the module's base value. Max stacks are set per upgrade by the module's design, not by rarity.
- **Evolution:** possible once all 3 slots hold max-stack upgrades. It swaps the module for its evolved prefab, which keeps the module's definition, so slotted upgrades still apply. It opens a 4th slot drawing from a pool specific to that evolution path. That pool should offer at least 2 upgrades, so evolving gives a choice (user, 2026-12-15: variety is good, and more 4th-slot upgrades are wanted rather than more base upgrades; later, today each path has 1). Once that slot holds a max-stack upgrade, the module's infinite upgrade unlocks, if it has one. Weapons have 2-4 paths, never 5 (user, 2026-11-23: the first batch's 2 each was not a rule). Paths differ in role, not only in size: one can be raw damage, the other utility that trades damage for control. Aim for an evolved prefab worth about ×1.6 in its role. Ship modules have 1-3 paths (at least 1, more where good ideas exist; user, block E): an evolved ship module has about ×1.5 its base values, for the power spike, plus a new mechanic that keeps its path distinct.
- **Evolving upgrades** (user idea, 2026-12-02; the mechanism is built, the evolved forms come with F2's proposals): when a module evolves, each upgrade in its slots turns into its evolved form, with slightly changed effects and room for more stacks, so a focused build keeps growing past evolution. One evolved form per upgrade, whatever the path (user: "let's not overcomplicate"). Room: Common 4 → 6, Rare 3 → 5, Epic 2 → 3. Legendaries keep 1 stack and get a twist to their effect instead, as far as good ideas exist (user). The core's upgrades evolve with core evolution.
  - Long term (user, 2026-12-08: "imo for now that's overkill"): 2-3 evolved forms per upgrade. How one is picked is open. Today an upgrade has one `evolvedForm`, so this needs code.
- **Infinite upgrades:** exactly **one per weapon and per ship module**, on its primary output stat (weapon damage, a ship module's main defensive stat). The ShipCore usually has none (see ShipCore above). Stats with natural limits stay finite: cooldown, projectile count, range, speed. Infinite upgrades never take a slot, appear only once the evolution slot holds a max-stack upgrade (user, 2026-12-10; before, right after evolution), and never count toward evolution. So every path of a module with an infinite upgrade needs a 4th-slot upgrade (`UpgradeValidation` checks). Each stack adds +10% within the upgrade, so the relative gain falls from 10% toward ~3% after ~25 stacks. How often it's offered is fine as it is (user, 2026-12-18: in a third to half of the drafts once a weapon is complete, picked "when i felt i dont have enough damage on my existing weapon").
- **Module bonus (investment)** (user idea from Deadlock, decided 2026-12-10; built in F2): every pick also grows a stat its module names, its *investment*, shown on the cards as "Module bonus". This is the growth that keeps pace with enemy scaling, so an upgrade's own effect can be about identity, situational, or a tradeoff. A pick is a stack of any upgrade (base, evolved, evolution slot, infinite). Evolving grows none (user, 2026-12-10: "Picking an evo path shouldnt grant module bonuses").
  - Per Common pick: a weapon +3% of its own damage (that weapon only); a ship module +3% max hull or max shields, or its own output (Repair Nanites +3% hull regen, Salvage Processor +1% scrap, Chain Grappler +3% ramming damage); a core upgrade the ship-specific stat it names (below). The same for weapons and ship modules (user): up to four ship modules can feed one stat, while each weapon feeds only itself, so going all in on one stat is a build choice.
  - 3%, not the first 5% (user, 2026-12-11, after the first playtest: a Yamato at level 289 with 42k shields, `Docs/Plans/ModulesAndBalance/F2-proposals.md` → "Playtest"). The other bonuses were cut by the same 3/5, rounded: Reaper's 10% to 6%, the 3% ones to 2%, scrap 2% to 1%.
  - Picks into one investment add up into one bonus, like stacks of one upgrade (user: "should add, not multiply"): hull picks from three modules add, so 24 picks give +72%.
  - Rarity factors, so a Legendary doesn't cut the total (user; the factors are my numbers, not confirmed): Rare ×1.4, Epic ×2, Legendary ×4, so a full slot is worth about 4 Common picks whatever its rarity. Evolved forms keep their rarity's factor, so their extra stacks bring a full slot to about 6; a Legendary's twist can't stack and counts ×6. Infinite picks count ×1, and infinite upgrades keep their own +10% on top (user).
  - Scrap grows +1%, a third of the rest (my exception: scrap compounds into more picks).
  - Only stats where more is always fine: no cooldowns, durations, or speed, since about 30 picks at −3% would erase a cooldown.
  - Cores (user: "theyre meant to define the ship"; one ship's upgrades can grow different stats). Every ship: max hull, max shields (Shield Cells, Quick Recharge), scrap +1% (Scrap Magnet). Bulwark: max hull; ramming damage +3% (its ram and burst upgrades). Flash: weapon fire rate during Overdrive +3%. Reaper: weapon damage for 4 s after Ghost +6% (up about a fifth of the time); max hull (Mending Shadow). Thunder: max shields; electric weapons' damage +2% (its EMP upgrades). Yamato: every weapon's damage +2%, worth about two weapon picks once it has 3-4 weapons, a playtest check; max hull (Flagship Plating).
  - Built as `InvestmentDefinition` assets (`CLAUDE.md`), listed per module in `Docs/Upgrades.md`.
- **Draft rule:** each upgrade draft has 3 options in shuffled positions. Two are skewed: one stacks an owned upgrade 80% of the time, the other 20%, and each offers an evolution 20% of the time. The third is free: it stacks 50% of the time and offers an evolution 60% of the time. An option without candidates of its drawn kind takes the other kind. An upgrade option first picks a module uniformly among modules with a candidate, then rolls rarity (70/20/8/2) with the existing fallback. With 9 modules the ship side gets 5 of 9 rolls, so there is no separate side share.
- **Evolutions are draft options and cost a level.** Evolution options appear only while a module is ready to evolve. Each names a ready module and one of its paths, picked at random; one draft never shows the same path twice, but can show both of a module's paths. With 3 options, at least one evolution appears in about 74% of drafts.
- **Rush or balance** is an intended choice. Rushing one module evolves it around level 14 (late sector 1) but leaves the rest bare, and its infinite upgrade then keeps competing for draft options. Balanced builds evolve later and grow evenly. Taking the highest rarity each time evolves around level 19; random picks around level 49. More stacks barely delay the rush (6-stack Commons: level 18). These levels assume evolution on readiness; as a draft option it comes about 1-2 levels later. If sector-1 evolutions should be prevented, add a minimum evolution level.

## Shields and damage types

Shields are a barrier that recharges between fights. Hull is the budget for the whole run.

**Shields** (`ShipCoreModule`):
- **Recharge:** after `ShieldRegenDelay` seconds without taking damage, shields refill from empty to full in `ShieldRechargeTime` seconds, divided by `ShieldRechargeSpeed`. The rate is a share of max shields, so +max shields keeps the recharge time constant. Any hit that takes shields or hull restarts the delay.
- **Recharge upgrades** raise `ShieldRechargeSpeed` by +% (linear, like `TimeScale`) and lower `ShieldRegenDelay` by −%. Don't lower `ShieldRechargeTime` with −%: it grows faster than linearly (4 × −20% gives ×5 speed).
- **Trickle:** the flat `ShieldRegen` always regenerates, even under fire. It's for niche upgrades, ship modules, and Thunder, not for general shield upgrades.
- Defaults: delay 2 s, recharge 8 s, trickle 0. Enemies keep the code default delay of 3 s.
- **Mid-wave recharge** (F1, 2026-11-30): in playtests the player took a hit every 1-2 s through most waves, and 1-2 a second with Strikers around, so with a 3 s delay shields almost never recharged mid-wave and every wave cost hull. Every ship's delay dropped by 1 s (Flash 0.5 s), keeping their order, and the Striker fires in bursts. Recharging under fire at a share of full speed was rejected (user): that's what the trickle is for.
- Bosses release their escorts as their health falls, not their shields, since shields come back.

**Hull regen** (`HPRegen`) is constant, even under fire. Most ships have none or a slow trickle; a ship without shields can have more. At about 300 s per sector, 0.1/s heals about 30 HP per sector and 1/s about 300. Flat regen doesn't grow with enemy scaling, so its value falls in later sectors unless upgrades raise it.

**Bulwark's hull repair** (F1, user, 2026-11-30). Bulwark has no shields, so the shorter shield delays did nothing for it: in playtest it lost 186 of 225 hull in Outer Belt's second wave and never recovered on its 1/s. It repairs between hits like a shielded ship, but slower, keeping its "long to regenerate" identity (user): the core's hull repair works like the shield recharge (user: the same way, for consistency). After `HullRepairDelay` (3 s) without damage, the hull refills from empty to full in `HullRepairTime` (50 s) ÷ `HullRepairSpeed`: 4.5/s at 225 hull, where shields refill in 5-8 s after 1.5-3 s. The rate is a share of max hull, so hull upgrades raise it too. Repair speed is 0 by default, so only ships and modules that grant it repair; Bulwark has 1. Any hit that takes shields or hull restarts the delay. Playtest 3 (Bulwark, died in wave 2: 11 Mite missiles for 224 to hull) showed it wasn't enough: Bulwark is too slow to dodge missiles, and its burst is hard to time for it, but it stays slow by design (user), so its trickle rose from 1/s to 3/s (user, 2026-11-30). Playtest 4 still died, in wave 4 (11 Mite missiles for 280 to hull in 29 s): Bulwark got 25% less damage taken built in (`DamageTakenMultiplier`, on top of its 25% less from rams, so rams take 44% less) and its ability's cooldown 20 → 16 s (user: base damage resist and a slightly quicker ability). Playtest 5 reached the Harbringer and lost, with a real chance (survive its normal mode, ram it with the ability during its Overdrive, wait out burnout): the ability lasts 6 s (was 5), the burst recharges in 2 s (was 3), and the Quick Burst core upgrade shortens it further (user, 2026-12-01). The player's burst now fires on any press off the ship itself, toward it (was: only 3+ units away; user: the burst was hard to time). Explosives deal 1.5× to hull and Bulwark has no shields, so Mite and Harbringer missiles dealt about 45% of its hull damage in that run (Harbringer missiles about 94 each): Bulwark takes 33% less from explosive sources on top of its 25% (`SourceTagsCondition` on the Explosive tag, like Blast Plating), so an explosive hits its hull at 1.5 × 0.67 × 0.75 ≈ 0.75×, the same as a kinetic hit (user approved an explosive resistance).
- **Skill-based strategies must be viable** (user, 2026-12-01): some ships and builds may rely on timing and positioning more than others (Bulwark rams the boss through its Overdrive), but they need to be able to win, not only to have a chance.

**Player ships:** their shields, hull, and regen are in "Ship base values".

**Purple (hardened) shields** (`HardenedShields`): while they're up, the ship ignores knockback and every on-hit effect from every source. The hit that breaks them still pushes and applies its effects. Regular shields block nothing.
- Enemies: bosses, and elites in high-tech sectors (Iron Reach, Storm Verge), never swarms. Outer Belt's minibosses don't get them: it's a sector of cheap ships (user, 2026-11-30). They can't be pushed or stunned until their shields break, which gives bosses a phase and prevents stun-locks. This replaces "knockback resistance by rank".
- Player: a ship module or upgrade (block E).
- They look dark purple and ominous: a dark shroud over the hull with a bright violet rim and ripples, and a purple shield bar.

**Debuff resistance** (planned, user, 2026-12-11; not built, see `Docs/Plans/ModulesAndBalance/F-tuning.md` → "Enemy and ship values"): a new stat. Minibosses get some, bosses a lot, so they don't die or get stun-locked easily once their purple shields are down, or without them. How it works and its values are still to decide.

**Damage types** (damage multiplier vs shields / vs hull):

| Type | Weapons | Shields | Hull | Role |
|---|---|---|---|---|
| Kinetic | Cannon, Shotgun | 1 | 1 | Reliable damage anywhere |
| Kinetic | Railgun | 1 | 1.4 | Heavy skill shot |
| Explosive | Missile, Mines | 0.5 | 1.5 | Area damage and knockback: crowd control against unshielded swarms, poor against shields |
| Energy | Laser, Tesla | 1.5 | 0.75 | Anti-shield |

- Blue Laser bypasses shields (multiplier −1: its damage goes straight to the hull).
- Evolutions keep their weapon's multipliers (user decision); only a defining mechanic changes one, like the Blue Laser's bypass.
- Enemy weapons follow the same table (user, 2026-11-30: enemy missiles and the Cinder's slag shell used 0.75 / 1.4 before).
- Sectors lean by identity (user, 2026-11-30): Outer Belt is cheap trash, mostly unshielded; Iron Reach is heavy military industry, hull over shields; Storm Verge is electricity and chaos, shield-heavy, so builds that invest only in hull damage struggle there. Kinetic stays neutral, so a bad sector order never ruins a run.

**Debuffs**, applied on hit. Upgrades grant them to weapons through `HitEffectsEffect`, with a chance per hit that stacks raise: every ship a shot pierces or a blast catches, and every blast of a Multicharge mine, rolls on its own (user). The same kind from different weapons doesn't stack: the strongest one applies, and weaker ones wait and take over when it ends (user). A 2 s slow that lands with a 0.5 s stun slows for the 1.5 s after it, so a debuff upgrade stays useful on a weapon that stuns on its own (Short Circuit on Shock Field). Hitting again with the same debuff extends it. Purple shields block all of them.

| Debuff | Effects (tags) |
|---|---|
| Exposed | `DamageTakenMultiplier` +X% (ShipCore) |
| Disruptor | `ShieldsOffline` (ShipCore): the shields that are left absorb nothing, so all damage hits the hull, and they don't recharge. Strong against shield-heavy enemies, so it's rare and short: the Laser's Disruptor is an Epic, 20% per stack (2 stacks), 2.5 s. It costs an energy build its own damage (1.5× vs shields, 0.75× vs hull) and pays off kinetic and explosive weapons |
| Jammed | weapon `TimeScale` −100% (Weapon): the weapons stop, briefly (0.3-0.5 s). The ship still moves |
| Slow | `Thrust` and `MaxSpeed` −X% (Movement) |
| Stun | `TimeScale` −100% (Weapon), `Thrust` −100% and `Drag` +1 (Movement), and the ship's velocity ×0.1 once; 0.3-0.5 s, Thunder's EMP 4 s |

A stun doesn't stop the ship dead (user): it keeps drifting with its inertia at a tenth of its speed, and the drag (linear damping) slows it to a stop. Weapon stuns and Thunder's EMP work the same way. *Tunable.*

Size a debuff upgrade by the value it gives the whole build, not by its own damage. Support works best as control (Vacuum Cannon, debuffs), not only as stat buffs.

**Damage over time and hazard zones ignore the weapon's damage** (found in F2, 2026-12-09; user: "that is really weird and could be the reason why those hazard zones (for example the nuke one) felt so weak even in middlegame"). Both deal a fixed percent of the target's max hull per second, set on the effect or the zone prefab, not a stat: Nuke's toxic zone 3% for 5 s (15% of max hull in total), Nanite Bombs 2%, the Cinder's slag 2% for 3 s. No upgrade reaches them, not even the weapon's damage upgrades, and the enemies' damage scaling doesn't raise the Cinder's slag. Rule (user, 2026-12-09): each gets its own damage number, raised by the same modifiers as the weapon's hit damage ("a seperate damage number for that effect and have it affected by the same modifiers as the hit damage itself"), so damage upgrades and enemy scaling reach it. Built in F2 (batch 7), with new values for the three; the user will go over the sources then, and some will probably get fixed damage (user, 2026-12-16). Until then they're true damage (see "Damage that depends on how you hit"): no modifier changes them, so marks, Exposed, Weak Point, Bulwark's resistances, and damage types leave them alone (user, 2026-12-16).

A debuff must be noticeable when it lands (user): about a 50% slow, or a full shutdown, not 10%. Upgrades scale it with a chance per stack (Impact Shock, Flashbang) rather than a weak effect on every hit.

Jams are full stops: short and rare rather than a partial slowdown (user, after Suppressive Fire's −25% fire rate kept the enemy shooting under the jam look). Suppressive Fire (Cannon): 15% per stack, 0.5 s. Short Circuit (Tesla) rolls its slow (34% per stack, −40% for 2 s) and its jam (15% per stack, 0.5 s) separately. Thunder Spear jams 0.3 s per hit.

## Ship base values

The 5 ships should be about equally strong at base, each in its own way. Yamato is the reference. It's the beginner-friendly ship: a full copy of its first weapon instead of an active ability. The other ships make up for that through their abilities and their ability upgrades, then through stat differences where needed (user decision). Each ship's traits follow its identity: Flash stays fragile and fast, so its ability never gives shields.

| Ship | Hull | Shields | Delay | Recharge | Trickle | Hull regen | Built in | Ability |
|---|---|---|---|---|---|---|---|---|
| Yamato | 100 | 75 | 2 s | 8 s | 0 | 0.25 | a copy of the first weapon in a 5th mount | none |
| Flash | 75 | 40 | 1.5 s | 5 s | 0 | 0 | weapon fire rate +20% (was +40%; user, 2026-12-09: "base fire rate + ability fire rate + berserk makes some crazy fire rate right from the bat") | Overdrive: speed ×2 and fire rate ×1.5 (was ×2, same change) for 5 s, cooldown 12 s |
| Bulwark | 225 | 0 | (2 s) | — | 0 | 3 (was 1), plus repair: full in 50 s after 3 s without damage | ramming damage 20 (others 10); 25% less damage taken, and 33% less from explosives on top (F1); burst cooldown 2 s (was 3) | invincible, ramming ×2, for 6 s (was 5), cooldown 16 s (was 20) |
| Thunder | 50 | 100 | 2 s | 8 s | 1 | 0.1 | electric weapons (Laser, Tesla) +33% damage | EMP: stuns everything within its blast for 4 s, cooldown 12 s |
| Reaper | 75 | 75 | 3 s | 8 s | 0 | 0 | backstab ×2 (others ×1.5) and backstab angle 135° (others 90°) for projectile and explosive weapons | Ghost for 1.5 s: no collisions, weapons off, speed −75%, hull +10/s, shields recharge at once ×2. Then weapon damage and fire rate +50% for 4 s, every weapon reloads at once, and for 1 s no enemy can target it (shots already flying still hit; shown by a light see-through tint), so the Reaper ambushes rather than gets ambushed (user, 2026-11-27). Cooldown 20 s |

Built-in bonuses are effects in the player prefab's `EffectManager` list, which are active from the start.

**Backstab** is a critical hit (user, 2026-11-27): a hit that lands from behind its target, within the backstab angle of straight above it (enemies face down), deals more damage. Every ship gets +50% on projectile and explosive weapons, at 90° (anywhere above the target). The Reaper gets a bigger crit and a wider angle: +100% at 135°, so its hits crit from the target's sides as well. The crit is a damage modifier with the from-behind hit condition, and the angle a weapon stat (`BackstabAngle`; user, 2026-12-16: "since there are upgrades that alter it it sounds like that should be a stat"), so upgrades can raise either. Rams, module blasts, and damage over time keep 90° and no crit. Beams and chains (Laser, Tesla) hit from where they start, below the target in practice, so they rarely backstab.

**Power estimate** (first pass, rough; block F's playtests replace it). Power = √(offense × defense ÷ 200).
- **Offense:** 1 = the first weapon at base. Reaper's backstab counts as +25%, and Thunder's electric bonus in full, for an electric build.
- **Defense:** effective HP over a hard wave of about 35 s with two 6 s breaks from damage: hull, shields, the shields recharged in the breaks, and regen over the wave.
- **Defense factors:** an ability factor (Bulwark ×1.3; Thunder ×1.15, since its EMP reaches radius 3) and a mobility factor (Flash ×1.3, Reaper ×1.1, Yamato ×0.9). Both are judgement calls.

| Ship | Before block E | Now |
|---|---|---|
| Yamato | 1.47 | 1.47 |
| Flash | 1.16 | 1.45 |
| Bulwark | 1.30 | 1.45 |
| Thunder | ~1.7 | 1.46 (1.26 without an electric weapon) |
| Reaper | 1.29 | 1.47 |

Flash's fire-rate cut (2026-12-09, after a playtest where it felt too strong) lowers its offense by about 24%, from 1.81 (1.4 × (1 + 5 ÷ 17)) to 1.38 (1.2 × (1 + 0.5 × 5 ÷ 17)), so its power is about 1.26 by this estimate. An ability's cooldown starts when it ends, so Overdrive is up 5 s of every 17 s. The estimate rated it even with the others, and play said otherwise, so play decides.

## Weapon base values

Weapons are matched by value for their role, not by equal DPS. Harder weapons (skill shots, close range, placement) may deal more; weapons that bring area control deal less. The Cannon, the reliable generalist, is the reference.

**Scenario:** a typical Outer Belt wave, about 4 enemies alive at 2-8 units from the player, with pools about 40% shields. Effective DPS = raw DPS × hit rate × targets per hit × damage-type factor (1 kinetic, 1.21 Railgun, 0.83 explosive, 0.94 energy for this pool). These are paper estimates from the code; run records measure them in play (`Docs/run_report.py`: DPS per source by run progress), and measured values replace them here.

| Weapon | Role | Target | Damage | Cooldown | Other | Raw DPS | Hit assumption | Est. effective |
|---|---|---|---|---|---|---|---|---|
| Cannon | Reliable generalist, auto-aim | 1.0 | 15 | 0.75 | range 8, speed 12 (was 8; user, 2026-11-26: faster, but clearly below the Railgun's 35) | 20 | 80% hits, in range 95% | 15 |
| Shotgun | Close range: risk | 1.2 | 5 × 8 | 1.0 | range 5, spread 20° | 40 | 55% of pellets hit, in range 80% | ~18 |
| Railgun | Straight-ahead skill shot | 1.2-1.3 | 90 (was 60) | 2.5 (was 1.75) | speed 35, hull ×1.4, knockback 6 (was 4); heavier shots at about the same DPS (user, 2026-12-09: it "didn't feel heavy"; on trial, "i feel like it would be too big of a change") | 36 | 40% hits (fixed forward) | ~18 |
| Laser | Straight beam, hits every enemy in line, anti-shield | ~1.15 | 40 | 1.25 | energy | 32 per target | 0.55 targets per beam | ~16.5 |
| Missile | Homing area damage and knockback | 0.85 | 30 | 1.75 | explosion 2.5 (radius 1.25) | 17 | 75% hits, 1.25 targets | ~13 |
| Mines | Placement, area damage and knockback | 1.05 | 48 | 2.0 | 3 mines, thrown ~2.7 units, proximity fuse 0.6 | 24 | 60% go off near enemies, 1.3 targets | ~15.5 |
| Tesla | Never misses, chains, flexible | 0.85 | 18 | 1.75 | chains 3 | 10 per target | 1.7 targets, in range 80% | ~13 |

Evolved Cannon: Minigun 3 damage every 0.09 s (33 raw DPS, ×1.67, range 6; user, 2026-11-25: half the damage, double the fire rate, was 6 every 0.18 s) for raw damage; Vacuum Cannon 12 damage every 0.9 s with splash 1.5 and knockback 10 for crowd control.

Evolved Shotgun: Eradicator 6 × 6 every 0.55 s (65 raw, ×1.6) for raw damage; Octuple Shotgun is eight weaker shotguns, one every 45° from its aim (`ProjectileDirections` 8), each 4 × 5 every 1.2 s with the Shotgun's 20° spread, for coverage; shotgun upgrades apply to every barrel. Evolved Railgun: Particle Accelerator pierces every enemy (−1 since F2), with shots at speed 70 (Railgun 35), 90 every 2.5 s, knockback 4. It was built as a copy of the Railgun's values, and moved with them on 2026-11-26 (user: at 55 every 1.5 s the Railgun was "just a more powerful cannon") and on 2026-12-09 (was 60 every 1.75 s); nothing ties the two, so block F may tune it on its own; Behemoth Rifle 240 every 3.5 s (was 160 every 2.5 s), knockback 8, plus 4% of the target's max hull (was 3%, raised with the slower fire so its share per second stays).

Evolved Missile: Rocket Swarm 4 small fast rockets × 11 every 1.5 s (29 raw, ×1.7), blast radius 0.75; Nuke 120 every 5 s, blast radius 3.5, leaving a toxic zone of the same size that deals 3% of max hull per second to enemies inside for 5 s. Evolved Mines: Multicharge mines explode every time an enemy comes close, rearming 0.5 s after each blast (user decision, against stun-locks with Flashbang), 35 per blast every 2.5 s, until replaced; Nanite Bombs 40 per blast, radius 2, no knockback, and every blast stuns 0.4 s and leaves nanites dealing 2% of max hull per second for 4 s. Damage over time and the toxic zone are true damage (no modifier changes them, see "True damage") and scale with the target's max hull (user decision), so they're weak early and keep up with enemy scaling.

Evolved Laser: Prism fires 3 beams in a fixed 45° fan, 22 damage each every 1.0 s (×1.55); Blue Laser 45 every 1.25 s, bypasses shields, and adds 15% of the target's current shields to each hit (×1.1 against unshielded enemies, ×1.65 against a 40%-shield pool). Evolved Tesla: Shock Field releases an EMP-like blast around the ship that reaches range 5, 20 damage every 2.5 s, stunning 0.5 s; each chain-target upgrade adds a pulse 0.3 s later at half the previous damage, without stun (user decisions). Thunder Spear locks onto the enemy in range 6 with the highest max shields, 12 damage every 0.5 s, and each hit jams its weapons for 0.3 s without stopping it (user decision: stun-locking it was too strong); each chain-target upgrade adds a bolt on it 0.1 s later at half the previous damage. With 3 chain upgrades, either deals at most ×1.9 per cooldown. Ball Lightning (a third Tesla path, user, 2026-11-24) is a long-range crowd-control sniper: it doesn't aim, firing an orb straight ahead every 2.5 s that flies at speed 6 for up to 4 s (or until it leaves the play area) and crawls at a quarter of that while it strikes. Every 0.2 s the orb strikes up to Chain Targets (3) enemies within Range × Chain Jump Range (2.7 × 0.6 ≈ 1.6; user: 2.5 was too big) for 8.5 each (user: hit much faster; then, after a test with three full upgrades, "it really needs a buff", keeping the 2.5 s fire rate: 42.5 per second per enemy in reach), with a 10% chance per hit to slow by 40% for 1 s (about as often per second as the earlier 25% every 0.5 s). It grows to its full reach over 0.2 s after launch, its strikes reaching as far as it has grown; estimated about 30 effective DPS before upgrades, about ×2.3 Tesla, since orbs only hit what's in their path; strong against groups, weak against spread-out enemies. Short Circuit's chances roll on every strike, 5 per second per enemy, which nearly locks enemies near an orb; kept as a combo for now (user). Its evolution upgrade, Lasting Charge (Common, 4): +9% damage and +8% orb lifetime per stack.

Stun durations are fixed, and stacks raise only the chance (user, 2026-12-08: "0.2 second stun is nothing"). This replaces the earlier per-stack durations (Impact Shock 0.2 s and Flashbang 0.25 s per stack). Each effect picks what stacks raise (`Effect.stacking`, user), so the rule is data. Impact Shock and Flashbang: 20% chance per stack to stun for 0.5 s; Heavy Shock (evolved) 20% for 1 s. Multicharge mines rearm, against stun-locks.

A bonus against debuffed enemies should pay off other weapons' debuffs, not the weapon's own (user). Exploit (+100% against debuffed enemies) is therefore the Cannon's Legendary and can't be taken with Suppressive Fire. The Tesla's Legendary is Discharge instead: enemies it kills release bolts at the 2 closest enemies for 50% damage, and their deaths discharge again. It's strong against swarms and weak against bosses. A weapon may have more than one Legendary (user): the Cannon also has Finisher (up to +100% damage the less hull the target has left) and Focus Fire (marks: +15% Cannon damage per mark, up to 5).

Evolved prefabs must survive the base weapon's upgrades, which carry over, and should keep them useful (user). Particle Accelerator pierced 5, not −1 (infinite), while Piercing Rounds existed, since a pierce of −1 would turn into 0 with its +1. Since F2 no Railgun upgrade adds pierce, so it's −1 again.

**Railgun identity** (user idea, 2026-12-01; F2). Behemoth Rifle with Piercing Rounds already pierced far enough most of the time, so Particle Accelerator's long pierce didn't feel like much, and Piercing Rounds was useless on it. Piercing Rounds goes, replaced by upgrades that scale the Railgun's other aspects. The two paths then split cleanly: Behemoth Rifle is high damage, knockback, and stun against a single target; Particle Accelerator is a laser-like projectile weapon that pierces every enemy in its line (−1 again since F2).
- Its F2 upgrades (`Docs/Upgrades.md`; user, 2026-12-08): Armor Piercing (hull damage), Quick Reload (fire rate after kills), Impact Shock (stun), Target Mark (expose), Steady Aim (damage while flying slowly; "standing still in that game is basically a death sentence", so it's an Epic at +50% per stack, full up to a third of max speed), Mass Driver (+1% per level per stack, was 1.5%: "+3% per level doubles damage output by level 30"), Uranium Slugs (percent max hull), Long Shot (distance).
- Evolved forms: mostly more stacks. Rapid Reload lasts 4 s, Heavy Shock stuns 1 s, Lasting Mark lasts 3 s. Far Shot also disrupts shields on hits from 6+ units away (user: rewarding long shots with effects, not a second stun).
- Evolution slots: Line Breaker (Particle Accelerator, multi-hit damage), Siege Slugs (Behemoth Rifle, marks).

**Knockback** (rework in E2, user decisions 2026-11-22; playtest: "feels ok for now"):
- A push adds knockback × push length to the ship's knockback velocity, away from the hit (every ship has mass 1 but the bosses, below). Pushes add up, but only to a **cap of 8 units/s** (`Ship.knockbackSpeedCap`) along the push. Volleys (Shotgun pellets) and streams (Minigun) still stack, up to the cap. The cap limits the total knockback speed, not a single push, so it stays (user, 2026-12-08, after a brief removal).
- **Bosses are heavy and hold their ground** (user, 2026-11-28: escorts pushed the Tempest into the middle of the map). Harbringer, Dreadnought, and Tempest have mass 10 with ten times the thrust (0.9, 0.7, 0.8), so they fly as before, but allies bumping into them barely move them. Collisions shove by mass; knockback is a velocity change and doesn't depend on mass. Their `CrowdBehaviour` strength is 0, so they don't give way to allies: the escorts keep their spacing by steering around them.
- **Knockback is its own velocity** (user, 2026-11-28, on trial: "will revert if it's worse"): a ship's velocity is its own (what its thrusters steer) plus its knockback (`Ship.KnockbackVelocity`). Thrusters steer, limit, and burst only their own part, so they never cancel a push, and steering never stops: a push plays out exactly as long as drag takes to fade it, the same for player and enemies. A wall or ship it runs into stops that part of it. This replaced a steering stop after each push (0.15 s, later scaled with the push for the player), which existed only because thrusters would otherwise cancel a push within a frame or two (Flash accelerates at about 78 units/s²). History: a stream of small pushes (the Striker's minigun, 10 shots a second) kept the player's steering stopped, and a Flash died locked between four Outer Belt ships; no stop at all for the player was tried next, and knockback couldn't be felt.
- **Every ship has base drag 2** (`MovementModule` default), so a push fades on its own: at most speed ÷ 2 units with engines off. An enemy pushed to the cap slides about 2 units, not across the screen. Thrust makes up for drag while flying: each ship got drag × cruising speed ÷ 100 more thrust, keeping its top speed (enemies 0.09-0.15, Striker steering 0.10; Bulwark steering 0.175, Yamato 0.32, Thunder 0.42, Reaper 0.75, Flash 0.78). That also makes enemies quicker off the line (about 9 units/s² from rest, was 4), which the user kept. A burst (Bulwark, Striker) coasts with lighter drag (`coastingDrag` 1) and its old braking until it slows to steering speed: Bulwark's 15 burst covers about 5 units, the Striker's about 2.5 (user: no drag flew across the map, full drag barely moved).

**Ramming** (rework in E2, user decisions 2026-11-22):
- A ram (first contact) deals the core's ramming damage × closing speed ÷ 6 (`ramFullDamageSpeed`): linear, no cap, no minimum. Its push and on-hit effects don't scale, so even a slow contact stuns with Ram Plating. Enemies flying at 2.5-4.5 ram for 40-75%; Bulwark's 15 burst for 250%.
- A **clinch** (ships staying in contact) hits every 0.2 s (`clinchInterval`) for 10% of a ram's full damage (`clinchDamage`): half the ram's damage per second, each side. Clinch hits don't push or apply on-hit effects. Both use the core's ramming stats, so ramming upgrades and ram resistances apply to both.
  - **Clinch upgrades don't work** (user, 2026-12-09): "if you're clinching with an enemy they're probably gonna just shoot you and you're not dodging". The only way it might work is jamming the clinched enemy's weapons, "quite a gimmicky build". So upgrades don't build on clinches (clinch damage, toughness while clinching); a ram build hits and gets away.
- **Ramming should be a viable build** (user, 2026-11-22), supported by upgrades. Playing Bulwark was hard: too little hull regen, too much enemy damage to survive ramming. Bulwark's values and enemy damage are block F's.
- **Ram sustain** (E2 task 4b, user-approved): lifesteal (a general core stat; a `ShipCore` source tag picks rams and clinches), toughness while clinching, ram resistance, hull resistance, and damage reduction against enemies close by when they fire.
  - Bulwark built in: 25% less damage from rams (with its 60% knockback resistance, 40 until F1).
  - Bulwark core: Ram Repairs (Rare, 3: lifesteal 10 per stack from rams and clinches). Iron Grip (25% less damage while clinching) and Battle Ram (pure ram scaling) are gone since F2 (clinch upgrades don't work, above); the ram build's core upgrades are Crushing Weight (3% of max hull added to ramming damage per stack), Shove (+1 ram knockback), Burst Guard (20% less damage for 1 s after a burst) and Juggernaut's stuns (`Docs/Upgrades.md`).
  - Shared core: Dense Hull (Common, 4: hull takes 4% less per stack), Close Quarters (Rare, 3: 8% less damage per stack from hits fired within 3 units), Braced Frame (Common, 4: 6% less damage from rams per stack).
  - Armor Plating: Leech Plating (Rare, 3: lifesteal 6 per stack from rams and clinches).
  - Chain Grappler (was Grapple Rig, then Hull Lock), a new ship module for the ram build (see "Content budgets" → "Ship modules").
  - For scale: a 50-damage burst ram heals 15 at lifesteal 30; a clinch at Bulwark's 20 ram damage deals 10 per second, healing 3 per second at 30.
- **Knockback resistance** (`KnockbackResistance` on the core, Flat 50 = half; 100 ignores knockback). Heavy enemies: Breaker 40, Striker 25, Harbringer 50 (after its purple shields break). Bulwark 60 built in (40 until F1; user, 2026-12-01), 100 during its ability. Upgrades: Impact Frame 25, Rage Armor 30 during the rage, Evasive Flight 30 during the boost, each per stack (3 stacks: 75, 90, 90).
- Explosions push with full knockback at their centre, falling to half at their edge (user decision). Values: Cannon 2, Shotgun 0.75 per pellet, Railgun 6 (was 4; 2026-12-09), Particle Accelerator 4, Missile 2.5, Mines 3, Minigun 0.3, Eradicator 0.5 per pellet, Rocket Swarm 1, Nuke 6, Vacuum Cannon 8, Behemoth Rifle 8 (the two at the cap). Block F retunes them with the enemy values.
- **Enemy weapons push harder** (user, 2026-11-28: under knockback as its own velocity, enemy pushes were barely felt; the player's Shotgun on enemies looked right). One scale by weapon type: minigun rounds 0.6 (the Striker), cannons 3 (the Bolt's light cannons 2), shotgun pellets 1.5, railguns and missiles 6. Energy weapons (Arc Bolt, Laser, the Tesla family) push 0. The player's own thrust is high, so a push on the player needs about twice a push on an enemy to read the same.

The Laser never gets knockback, from its base values or from upgrades: it's not that kind of weapon (user decision).

## Upgrade power by rarity

**Upgrades define builds, not stats (user rule, 2026-11-28).** Most upgrades shouldn't exist to scale a ship's numbers (damage, hull, shields). They should shape what a module does and what a build is about, while making it stronger overall. A flat bonus like "+9% damage" or "max hull +8%" doesn't change a module's focus or behaviour, takes a slot for a scaling that infinite upgrades already give, and so there's no reason to pick it. Upgrades should have use cases: better in some builds, worse in others, never objectively good or bad. Flat scaling belongs to infinite upgrades (and level-scaled effects, sparingly). Run records agree: across all runs so far, Hardened Shells (+9% Cannon damage) was picked 1 time in 56 offers, Reinforced Hull 0 in 30, Heavy Warheads 1 in 26, Shield Cells 3 in 38. As of this rule, 28 of the 158 non-infinite upgrades are pure scaling with no condition (22 base, 6 evolution): every weapon's "+9% damage", the ship modules' "+5-8% hull or shields", and several core ones.

**Rarity sets the kind of upgrade** (user, 2026-12-02). Simple upgrades are fine; Commons used for scaling are not ("and they're not even good at it"). Every non-infinite upgrade is for building the ship the way the player wants it, not for raising a number:
- Commons are simpler: one clear effect that leans the module toward a style.
- Epics and Legendaries have higher payoffs, niche mechanics, or conditions: high risk, high reward.
- Uptime upgrades (the cooldown or duration of an ability or a module's trigger) are build choices and stay: have the effect more often and longer, or stronger in bursts, depending on the playstyle (user).

**Synergies are the goal, not broken builds** (user, 2026-12-09, on Bulwark's evolved combinations: Fortress with Unbroken invincible 53% of the time, Field Rebuild with Unbroken repairing 90% of max hull per use, Burst Armor with Rapid Burst at 60% less damage while bursting): "good synergies which play off of each other's strong sides and give a good advantage at certain conditions, but not outright op gamebreaking stuff. that's the feeling i am aiming for". Upgrades that combine should be strong together under their conditions; no combination should win without them.

Percent of the targeted module's main output. Higher rarities fill a slot in fewer picks and give more per slot, so they carry tradeoffs or conditions. The table is a guideline: rarity sets roughly what a full slot is worth, and each upgrade's stacks follow its module's design. What matters is that rarer upgrades are stronger but more specific, situational, or costly. Per-stack values are round numbers in every upgrade, existing ones included (user, 2026-12-08: "+9%" looks uneven; 2026-12-09: "extends to all upgrades"), so treat the Rare and Epic values as guides and round them per upgrade.

The table prices only the upgrade's own effect. Every pick also grows its module's Module bonus on top ("Module structure"), so plain scaling upgrades have no reason to exist: the pick itself is the scaling, and a Common that only changes how its module plays is a fine pick. F3's model retunes the enemy keys with it.

| Rarity | Stacks | Per stack | Full slot | Cost to use |
|---|---|---|---|---|
| Common | 4 | +10% | +40% | None. Simple: one clear effect that leans toward a style, not a plain stat |
| Rare | 3 | +17% | +50% | Narrower target or a mild condition |
| Epic | 2 | +37% | +75% | Higher payoff: a niche mechanic, a condition, or a clear tradeoff |
| Legendary | 1 | ×2 or a mechanic | ×2 | Highest payoff: a mechanic, a heavy tradeoff, or very situational |

Legendaries mostly have 1 stack, so one pick fills a slot, but that's no rigid rule: a design may give one 2 stacks (user, 2026-12-18, after a Flash run whose Cannon evolved at level 7 on two early Legendaries).

Draft weights: Common 70, Rare 20, Epic 8, Legendary 2. The core's `UpgradeLuck` stat multiplies the Rare, Epic, and Legendary weights by (1 + luck ÷ 100).

**Defense scales like offense** (user, block E). Enemy damage grows at the same pace as enemy durability, so weapons and their upgrades must not outgrow the core, ship modules, and their upgrades. Defensive upgrades therefore scale too:
- percents of the whole hull or shield pool, which multiply every flat from the ship and its modules;
- resistances (`DamageTakenMultiplier`, `ShieldDamageTaken`, `HullDamageTaken`), each of which multiplies effective HP;
- percent-of-max regen (`HPRegenPercent`, `ShieldRegenPercent`), next to the flat `HPRegen` and `ShieldRegen`; each module or upgrade picks the one that fits;
- level-scaled percents.

Flats go only in module base values and small enablers (Shield Cells' +5 shields, so Bulwark gets some too).

**Damage reduction** is allowed, preferably specific: damage to shields or to hull, or damage from one kind of source (a resistance with a hit condition, such as `Explosive` sources or rams). Stacking stays as for every stat: stacks of one upgrade add, separate effects multiply. No code limits these stats: upgrades simply never add up to −100% by design (user).

**Ability upgrades don't scale drawbacks** (user). No ability-strength (`EffectMultiplier`) upgrades for abilities with a drawback, since Ghost's −75% speed at ×1.33 is a full stop. Upgrades add separate buffs to the ability instead (`BuffEffectsEffect`, during it, or after it with a `DelayedEffect`), or change its duration, cooldown, or size.

**Level scaling as a tradeoff.** An Epic or Legendary effect can grow with the player's level through a stat effect's `perLevel` modifier, which is added once per level on top of its base value. It's weak when taken early and strong late, and it stops growing at level 100 (user, 2026-12-11: at level 289, Expanding Cells and Veteran Hull were ×5.3 each. I proposed 80, sector 5's end in the level plan; the user made it 100 "for counting simplicity". `GameController.levelScalingCap`, *tunable*). Past that, the Module bonus and infinite upgrades carry the growth. Size it so it reaches the table's full-slot value around the level where such upgrades are usually taken, and stays below it before then.

**Percent max hull damage as late scaling.** A Damage Flat modifier with the target-max-hull condition adds a percent of the target's max hull to each hit (max hull, the same against bosses). It's nearly worthless early (2% of a 30-hull enemy is 0.6) and grows exactly with enemy scaling. It's a boss and miniboss shredder, so it belongs on slow, heavy-hitting weapons (Railgun, Laser, Mines), not on fast or multi-projectile ones (user, 2026-11-29): a Minigun with Depleted Uranium fired about 13 hits a second at 3% each and melted the Dreadnought's 4,000 scaled hull in under 2 s. Don't fix such a mismatch with code (per-weapon shares, boss resistances); give the upgrade to a weapon it fits.

**Every weapon gets at least one late-scaling upgrade**, level-scaled or percent max hull damage, usually an Epic or Legendary that's weak early (user decision). Without one, a weapon whose upgrades are all flat stats falls behind enemy scaling. Level-scaled ones stop at level 100, so in endless only percent max hull damage keeps scaling with the enemies (and the Module bonus with the picks). Control (stun, slow, jam, knockback) doesn't need scaling: it works the same on a ×40 enemy.

**Damage that depends on how you hit** (user direction: more of these). Each is a Damage modifier with a hit condition (F2 damage rework, user, 2026-12-16), so a new one is a new condition and upgrades use it without code. The condition says how much the modifier counts for a hit: fully, not at all, or once per unit of something. Percents multiply each other.

**True damage** (user, 2026-12-16: "lets keep those bonuses unaffected by modifiers. we can call that 'true damage' as it is called in other games"). Percents of something (the target's max hull or shields, the attacker's max hull), damage over time, hazard zones, and reflected damage (Spiked Armor; user, 2026-12-16: "yes, makes sense") are true damage: no modifier changes them. Not damage percents (user: "a percent part with enough multipliers would oneshot everything"; this replaces the earlier decision that the bonuses multiply percent max hull), and not Ironclad's "deal 25% less". Not the target's damage taken, up or down (marks, Exposed, Bulwark's and the Hammer's resistances; user: "3% of max hull damage should not turn into 6% max hull if the target is exposed for +100% damage"). Not damage types, and not the shield and hull resistances (user: "for consistency and simplicity lets assume that percent changes are top-level and in all cases are unaffected by any modifiers"; the user "thought about it differently", so this may be revisited). Only the hit's share scales it (a Tesla jump, a clinch, a ram's speed; user: "thats good").
- A hit's damage is worked out in two steps, each adding its flats, then multiplying by its percents (user: "(previous + flat_x) * relative_x"): (base + flats) × every damage percent, then the true damage added and the whole multiplied by the hit's share. Damage taken, damage types and resistances apply to the first part as it lands.
- The true damage lands after the rest of the hit: on the shields unless the hit bypasses them (a shield multiplier of 0 or less, or shields offline), then on the hull.
- What changed (my numbers): Railgun's Uranium Slugs and Core and the Behemoth's 4% lose the Railgun's ×1.4 to hull (up to ×2.24 with Armor Shredder; a Behemoth with a full Uranium Core and Armor Shredder goes from 29% to 13% of max hull per hit). Breaching Charges loses ×0.5 / ×1.5, the Laser's Melting Beam ×1.5 / ×0.75, and Bulwark's resistances no longer shrink the Cinder's slag. Reflected damage no longer grows with marks and Exposed on the attacker, and the Hammer's −30% from rams no longer cuts it (it counted as coming from the reflecting ship's core).

| Condition | The modifier counts | Fits |
|---|---|---|
| target max hull | once per 100 max hull of the target: Flat 3 is 3% of it, added to the hit as true damage | late scaling, Behemoth |
| target shields | once per 100 current (active) shields of the target, like max hull. With a shield bypass the whole hit goes to the hull, so it punishes shielded targets | Blue Laser |
| fired distance | once per unit from where the shot was fired to the target; a negative percent falls off | Railgun (Long Shot), Cannon (Long Barrel), a close-range Shotgun |
| enemies hit before | once per enemy the shot hit before this one: pierced, caught earlier in the blast, or earlier in the Tesla chain, the same rule for every weapon (user decision). A laser beam's hits count the same way, in no set order. At most 5 (user decision), so area weapons in dense waves don't multiply their damage without limit | Tesla, piercing Railgun, Laser, explosives |
| target hull missing | times the share of hull the target is missing: in full at 0 hull | finishers: Cannon |
| target debuffed | against targets carrying any on-hit debuff | combos with support weapons |
| debuff kinds | once per kind of debuff on the target beyond the first, at most 2; kinds are told apart by their looks (my inference) | Full Exploit |
| target above | against targets above a share (half) of their hull and shields together | Opening Shot |
| fired slowly | in full while the ship flew at up to a third of its cruising speed when it fired (pushes left out), falling to 0 at full speed. A burst thruster counts against its steering speed, so a burst is full speed (my inference) | Railgun (Steady Aim) |
| attacker max hull | once per 100 max hull of the attacking ship | Bulwark's rams (Crushing Weight) |
| from behind | on backstabs (above) | every ship's trait |

Fire rate after kills is a `TimeScale` modifier while the weapon killed within a few seconds (a module-event condition on kills; Quick Reload 3 s, Executioner 3 s); each kill restarts it, no stacking. Spin-up is a trigger on the weapon's shots, at most every 0.3 s, adding a stack of +1% fire rate up to 10, each stack fading 0.4 s after the last one (so it's full after about 3 s of firing and winds down over 4 s; my inference). `RicochetChance` on projectiles is the chance a shot bounces on after a hit to the closest enemy it hasn't hit, within the weapon's ricochet range (4). Each bounce rolls again, and a bounce doesn't use up a pierce (my inference), so at 50% a shot hits about one more enemy in a crowd, at 75% about three (Ricochet, Cannon).

A shot carries what it was fired with, the attacker's state included: nothing changes while it flies (user decision). The target's own numbers (damage taken, resistances) count as the hit lands, on everything but its true damage.

**Marks** (user idea, 2026-12-10; replaced focus fire everywhere in F2, user, 2026-12-14: "yes i would like them replaced everywhere"). A mark is a stackable on-hit effect that isn't a debuff (the base `Effect`'s `isStackable`, and `isDebuff` off, user: "having it flexible like that is a better architectural choice"): more damage taken from one weapon's hits (`DamageTakenMultiplier` on the core with a source-tags condition), per mark, up to a maximum (5 so far). Each hit while it lasts adds a mark and refreshes its time; when it runs out, every mark goes. The hit that adds a mark doesn't count it yet. Marks stay on each enemy when the weapon switches targets, and weapons that hit several enemies mark them all (every pellet, pierce, blast, and chain link). Purple shields block them like any on-hit effect, so bosses take marks only once their shields break. A mark isn't a debuff, so it doesn't switch on bonuses against debuffed enemies (Exploit). No look for now. Focus Fire (Cannon, 3 s), Siege Slugs (Behemoth Rifle, 8 s, since it fires every 3.5 s), and Locked On (Thunder Spear, 3 s) use them.

**Legendaries deepen their weapon's identity** and compose with both of its evolutions (user decision). A Legendary that rewrites how a weapon works (a shotgun that fires one slug, a railgun that aims) erases what makes the weapon distinct and breaks its evolved prefabs; that belongs in an evolution path instead.

Different weapons may have similar upgrades (the same debuff, the same bonus), as long as each fits its weapon (user).

Base upgrades should stay useful after either evolution (user). When a path changes what a stat means, it keeps the stat working in a new way: on Shock Field and Thunder Spear, chain-target upgrades repeat the strike (another, weaker blast or bolt) instead of jumping to new enemies (user decisions).

A full pool is about 6 Common, 3 Rare, 2 Epic, and 1 Legendary per module. That mix is a guideline, and pools may differ per module. Every upgrade follows the table above, so adding upgrades later widens choice without shifting the balance.

## Content budgets

**Sectors** (all 5 must match):
- 600 base scrap in total, within 2%.
- 8-10 waves. The last wave group is a single boss wave.
- `SectorDefinition` warns in the editor when a sector breaks one of these rules.
- Equal difficulty is checked by playtest, not by a stat total. Health + shields ignores enemy damage and shield regen, so it doesn't show whether two sectors are equally hard.

**Waves:**
- Short and frequent: about 15-20 enemies per regular wave. A sector whose enemies press harder each can have fewer alive at once, and then fewer per wave with more scrap each, so its length stays about the same (Storm Verge: 3 at once, 11-15 per wave).
- Use `waveOrder` groups so difficulty ramps through the sector, with the order varying within each tier. Outer Belt's tiers: a calm opener (1), light waves (2), medium waves (3), heavy waves led by Strikers and Breakers (4), and the boss (5).

**Outer Belt** (block A, matched to Iron Reach and Storm Verge in block F1, user-approved 2026-11-30). Cheap, fragile ships, mostly unshielded, so explosives shine. Before F1 its ships dealt 2-3× the damage per second of their counterparts in the other sectors, and a Mite's missile could one-shot a late-run ship; damage per hit was lowered, fire rates kept. The Dart, Mite, and Skiff lost their shields, half of it moved to hull.

| Ship | Hull / shields | Speed | Weapon | Damage per second | Extras | Scrap |
|---|---|---|---|---|---|---|
| Dart | 25 / 0 (was 20 / 10) | 3 | 2 cannons 3 every 1.6 s and 1 s (was 5) | 5 | — | 3 |
| Scout | 30 / 20 | 2.5 | 2 cannons 6 every 1.5 s (was 10) | 8 | — | 3 |
| Skiff | 35 / 0 (was 30 / 10) | 4.5 | shotgun 3 × 5 every 1.5 s (was 8) | 10 | — | 2 |
| Mite | 25 / 0 (was 20 / 10) | 3 | homing missile 12 every 2 s, explosive 0.5 / 1.5 (was 25 at 0.75 / 1.4: 35 per hit to hull, now 18), blast diameter 2 (was 1; user, 2026-12-01: even Bulwark outran its blasts); speed 4.5, turning 100°/s, seeking range 4.5 (user, 2026-12-01: fire rate, speed, steering, and homing range slightly lowered, from every 1.75 s, speed 5, 120°/s, range 5) | 6 (9 to hull; was 7 and 10) | — | 3 |
| Striker | 50 / 75 | burst 10 | 2 minigun cannons 1.8 every 0.2 s (was 2.7), in bursts: 1.5 s of fire, then 3 s with weapons off (`StrikerBursts`) | 18 in a burst, 6 averaged | knockback resistance 25 | 7 |
| Breaker | 100 / 75 | 2.5 | shotgun 3 × 6 every 2 s (was 8), cannons 4 every 1.6 s and 1.4 s (was 5) | 14 | knockback resistance 40 | 9 |
| Harbringer | 500 / 500 | 2.5 | 3 cannons 8 every 0.75, 0.75, and 0.5 s (was 15); missile 30 every 1.75 s, 0.5 / 1.5 (was 50 at 0.75 / 1.4), blast diameter 2.5 like the player's Missile (was 1; user, 2026-12-01), speed 7, turning 100°/s and seeking range 4.5 like the Mite's (user, 2026-12-01: slightly lowered with the Mite's, from every 1.5 s, speed 8, 120°/s, range 5) | ~54; ~45 averaged over Overdrive (+50% fire rate, 5 s) and burnout (jammed, 5 s) (was ~57 and ~47) | purple shields, knockback resistance 50, mass 10 | 46 |

For comparison, the counterparts' damage per second: Tick 4, Coil 4, Hull 5, Bolt 12, Shade 16 (cloaked a third of the time), Spear 7 (28 per hit to hull, straight down), Cinder 5 plus slag, Pike 11, Warden 10, Storm 4 plus stun, Dreadnought ~42, Tempest ~37 plus its orbs.

**Iron Reach** (E2 6b, user-approved first numbers, revised after the first playtest). Each enemy mirrors an Outer Belt role, tougher and slower: Hull ↔ Scout, Hammer ↔ Skiff and Dart, Coil ↔ Dart, Spear ↔ Mite, Warden ↔ Breaker, Cinder ↔ Striker, Dreadnought ↔ Harbringer. Thrust is 0.04 + 2 × speed ÷ 100, as for Outer Belt.

| Ship | Hull / shields | Speed | Weapon | Extras | Scrap |
|---|---|---|---|---|---|
| Hull | 90 / 0 (was 60; user, 2026-11-28) | 2 | Cannon 10 every 2 s | knockback resistance 30 | 4 |
| Hammer | 80 / 0 (was 50; user, 2026-11-28) | burst 11 every 2 s (was 9 every 3 s; user, 2026-11-28: faster), steering 2.25 (was a plain thruster at 3.5; user, 2026-11-26) | none; ram 15, scaled by closing speed (full at 6), so a dash hits about ×1.5 | knockback resistance 40, ram damage −30% | 3 |
| Coil | 30 / 10 | 3 | Arc Bolt 6 every 1.5 s, energy (shields 1.5, hull 0.75), range 10, speed 8, fixed straight ahead (no aim); a hit shocks the hull like a Tesla strike, no sparks. Top row, 2 below the highest spot (was a long band 6-8 above the player, within 6°) (user, 2026-11-26: a long-range attacker) | — | 3 |
| Spear | 25 / 5 | 2.5 | Railgun 20 every 3 s, straight down | — | 3 |
| Warden | 160 / 60 | 2 | Railgun 60, only after an Anchor | purple shields, knockback resistance 40; Anchor from 3 s, every 6 s: 2 s of aiming (thrust −100%, targeting line), then one shot | 9 |
| Cinder | 140 / 50 | 2.5 | slag shell 15 every 3 s, blast 2.4, homing like the Mite's missile (seeking range 5; user); burning slag 2% of max hull per second for 3 s | purple shields, knockback resistance 30; Phase Shunt when under fire (5 hits in 3 s), cooldown 8: 1.5 s ghost (ships pass through it), weapons off, invincible (user, 2026-12-01: it should mirror the player's phase, invincible and intangible) | 7 |
| Dreadnought | 1000 / 300 (was 1300 / 500, above the other bosses' 500 / 500 and 600 / 600; user, 2026-11-29. It "died instantly" to a Minigun with Depleted Uranium, an upgrade problem, see "Percent max hull damage") | 1.5 | Particle Accelerator 60 (was 120, which one-shot even a Bulwark with 644 hull and 62.5% less damage taken at M 18.3; user, 2026-12-10: it "should approximately oneshot weaker ships and leave some hp to the bulwark", "lets do 60 for now"), only after a Broadside; 2 Cannons 12 every 0.8 s (was 1 s; user, 2026-11-29) | purple shields, knockback resistance 60; Broadside from 3 s, every 10 s: 3 s of aiming (thrust −100%, targeting line on the Particle Accelerator), then one shot; the cannons fire as usual | 46 |

Snipers (Spear, Warden, Dreadnought) and the Coil hold a row at the top of the screen and follow the player sideways (`Side.Top` since 2026-11-27; before that, a band within 4° of straight above, and at 25° they never lined up), and barely wander. They stay slow: they harass and keep the player moving, not one-shot them (user, 2026-11-26). Minibosses stand out by purple shields (in high-tech sectors) and toughness, not size: scaling sprites is bad practice (user, 2026-11-26). After the first playtest (user, 2026-11-26): Warden 120/40 → 160/60, Cinder 100/30 → 140/50, both with purple shields; Dreadnought 900/200 → 1300/500, Broadside from 6 s every 12 s → from 3 s every 10 s, since it died before its second one. Aimed shots (user, 2026-11-26: the line was still confusing): the Warden's and Dreadnought's railguns fire only after aiming, one heavy shot each time, at about their earlier damage per second (Warden 25 every 2.5 s → 60 every 6 s; Particle Accelerator 30 every 2.5 s → 120 every 10 s). Built from parts: the railgun's own reload is 100 s, so it never fires on its own, and the ability's after phase is an `InstantReloadEffect` on the Railgun tag, which loads exactly one shot. The Spear keeps firing on its own, with no aim. Waves (599 scrap, 142 enemies): Patrol (1), Picket and Ram Line (2), Gun Line and Bombard (3), Siege, Foundry, and Iron Wall (4), Dreadnought with 2 escorts at start and the rest in 2 groups (5). Ram Line keeps 3 alive at once, one spawning every 2 s (was 5 and 1 s; user, 2026-11-26: it pressed like Outer Belt's swarm).

**Storm Verge** (E2 6c, user-approved first numbers, 2026-11-27; revised after playtests, approved 2026-11-29: "felt OK"). Each enemy mirrors an Outer Belt role: Tick ↔ Dart, Zap ↔ Mite, Bolt ↔ Scout, Shade ↔ Skiff, Storm ↔ Breaker, Pike ↔ Striker, Tempest ↔ Harbringer. Shield-heavy, and every weapon but the Bolt's Minigun and the Shade's Shotgun is energy (1.5 vs shields, 0.75 vs hull). No weapon here hits without a chance to dodge (see `Docs/Design.md`). Thrust is 0.04 + 2 × speed ÷ 100.

| Ship | Hull / shields | Speed, movement | Weapon | Extras | Scrap |
|---|---|---|---|---|---|
| Tick | 15 / 25 | 4; band 4-6 above within 20°, erratic (wander 1) | Arc Bolt 5 every 1.2 s, straight down, range 10 | — | 4 |
| Zap | 20 / 30 | 2.5; top row (1.5 down), erratic | Ball Lightning: an orb every 2.5 s (was 4; user: too slow) at speed 5, strikes 3 every 0.25 s within 1.2 (range 2 × jump 0.6) | 15% per strike: slow 40% for 1 s; 10% per strike: jam 0.5 s; every strike: a 0.1 s micro-stun, weapons and engines off and speed halved (not cut to 10% like a full stun, which would pin the player in the orb; user: guaranteed and sticky, a chance was worse since stuns sometimes came several in a row; built-in `HitEffectsEffect`s on the Tesla tag) | 5 |
| Bolt | 45 / 40 | 2.5; band 2.5-3.5, steady | 2 light cannons 3 every 0.5 s each (user's change from one Minigun), aimed, range 5, speed 10, cannon rounds, knockback 2 | knockback resistance 20 | 5 |
| Shade | 30 / 30 | 4.5; band 2.5-3.5, lunges | Shotgun 4 × 6 every 1.5 s, range 5, spread 20°, knockback 1.5 per pellet | Cloak from 3 s, every 7 s: 2 s ghost with weapons off, then weapon damage +50% for 2 s | 4 |
| Storm | 120 / 90 (was 80 / 140; user, 2026-11-28: "too hard to kill", but keep its ominous approach; then more hull) | 2; band 2-3, steady | Shock Field 12 every 3 s within 3 (was 3.5; user: slightly smaller); stuns 0.4 s (user: keep the stun) | purple shields, knockback resistance 30 | 10 |
| Pike | 60 / 120 | 3, a plain thruster (was a burst thruster; user, 2026-11-28); top row (0.5 down) | Laser 45, only after an aim: from 3 s, every 4 s (was 6), 1.4 s of aiming (was 2; thrust −100%, targeting line); jams 0.5 s on hit | purple shields | 9 |
| Tempest | 600 / 600 (shields were 900; user, 2026-11-28) | 2; top row (0.5 down); heavy like every boss (mass 10, thrust 0.8, crowd strength 0; see "Knockback") | Ball Lightning every 2 s (was 1.33 s; user, 2026-11-28: slower), 5 per strike, each strike the Zap's micro-stun (user: consistent with it); 2 Arc Bolters 12 every 0.9 s each, range 20, straight down (user added them at 20 every 1.2 s: "kills me basically instantly"; then ×3 fire rate and ×2 range, then down to ×2 fire rate, then 0.6 → 0.9 s, user); Laser 50 (was 70) after a 1.75 s aim, every 5 s (from 3 s), jams 0.5 s; it keeps moving while it aims (`AimLineVisual`: the targeting line without the engine cut). No Shock Field: a long-range boss (user) | purple shields, knockback resistance 60. No EMP (user, 2026-11-28: removed). It had one on a timer, from 5 s, every 12 s, a red pulse 12 across that stunned for 1 s (a "too close for too long" trigger would have killed close-range builds; jamming for 1 s was "lame", 3 s of stun too long) | 46 |

Tempest needs constant pressure (user, 2026-11-27, after the first fight: 227 s, the player took 265 shield damage and no hull damage; "too easy to just dodge everything, tedious with how much hull and shields it has"): Ball Lightning 4 → 2.67 s and Arc Bolters 1.5 → 1.2 s (+50% and +25% fire rate), the aim no longer stops it, the Jammer reaches 12 (was 8), and its escorts come in 5 groups down to 15% hull (was 2 groups by 25%) after the 2 at the start. Then (user: "still too little firepower") Arc Bolters 8 → 12 and Ball Lightning strikes 4 → 5.

Long-range ships whose weapons fire straight down hold a row at the top (`Side.Top`, user, 2026-11-27) at their own depth below the highest spot: Spear, Dreadnought, Pike, and Tempest 0.5; Warden 1; Zap 1.5; Coil 2. The Tick keeps its band above the player, since it harasses from mid range.

Waves (610 scrap, 113 enemies): Static (1); Crackle and Downpour (2); Ambush and Thunderhead (3); Lancers, Eye of the Storm, and Squall (4); Tempest with 2 escorts at start and the rest in 5 groups (5). Fewer ships alive at once than the other sectors (user, 2026-11-28: the pressure felt off; its stuns, slows, and orbs press harder per enemy): at most 3 in regular waves (was 4; Static stays at 2) and 4 with the Tempest (was 5). To keep the sector about as long, waves after Static have about a fifth fewer enemies (11-15, below the usual 15-20; 143 → 113 in total), and every enemy but the Tempest gives about 25% more scrap (Tick and Shade 3 → 4, Zap and Bolt 4 → 5, Pike 7 → 9, Storm 9 → 10) to keep the sector's 600. The aimed laser uses the Iron Reach parts: a 100 s reload, and an `InstantReloadEffect` on the Laser tag as the aim's after phase; the aim's targeting line marks Railgun- and Laser-tagged weapons. Enemy beams are red (`EnemyLaser`, a variant of the player's beam).

The Striker fires Minigun-like Cannons since 6b, every 0.2 s (2.7 per round until F1, now 1.8; Docs/Design.md). Since F1 it fires in bursts (user, 2026-11-30): a steady stream of small hits kept resetting the player's shield delay while dealing little damage. Its enemy ability (`StrikerBursts`, an `AliveForCondition` timer, 1.5 s after it appears, every 4.5 s) turns its weapons off for 3 s, so it fires for 1.5 s and pauses for 3, longer than any ship's shield delay. Minigun shots look like one (user, 2026-11-26): small rounds whose trail is 2/3 as long as the Cannon's (`MinigunBullet`, `EnemyMinigunBullet`: 0.133 s against 0.2 s), and the Striker's knockback is 0.3 per shot like the player's Minigun (was 2).
- Boss wave: the boss starts with a small escort, and the rest of its wave is released as it takes damage. A boss shouldn't fight alone, and its minions shouldn't overshadow it.

**Modules:**
- **No hidden mechanics** (user rule, 2026-11-26): a weapon's, ship module's, or upgrade's description states every limit and condition on what it does: caps (5 marks, multi-hit's 5 enemies), triggers and their counts, cooldowns, and drawbacks. A limit the player can't read is a bug in the description. Existing descriptions haven't been checked against this yet (later, `Assets/ToDo.md`).
- Each weapon at base: about the same value as any other weapon, judged by role rather than equal DPS. Weapons that are harder to use (skill shots, close range, placement) may deal more; weapons that bring control or support deal less. See "Weapon base values" (block D).
- Each ship module at base, counting its unique bonus: about the defensive value of the bare ShipCore, so one ship module roughly doubles a fresh ship's durability. Grant flat amounts where possible: percents from different modules multiply (+200% and +200% give ×9), while flats add up as the model assumes.
- Fire-rate bonuses use `TimeScale`, not Cooldown reductions. DPS grows linearly with TimeScale (+36% gives +36%), while Cooldown −36% gives +56% and −100% fires every frame.
- Effects scaled by a multiplier (an ability's `EffectMultiplier`, enemy scaling) avoid negative percents unless the drawback should grow with it: −75% at ×1.33 is −100%. A percent below −100% counts as −100%. Ship modules have no multiplier (user, block E): every module upgrade is a concrete stat or a buff effect.

**Ship modules** (*tunable*). Sized at about +175 effective HP each, about one fresh ship, except where a module's role replaces that (block E, user): Repair Nanites gave more health than its role needs, and Salvage Processor's cost is only its slot. Regen is a share of max hull, so it grows with the hull.

| Module | Passive (ShipCore) | Trigger → buff (duration / cooldown) |
|---|---|---|
| Armor Plating | +150 health, +10 ramming damage | none |
| Shield Capacitor | +100 shields, shield recharge speed +25% | none |
| Repair Nanites | hull regen 0.6% of max hull/s | none |
| Salvage Processor | scrap gain +0.3 | none |
| Phase Shroud | +100 health | Hull damage → Ghost with weapons off, 3s / 15s (cooldown was 10 s, user, 2026-11-28; the paths too; ghost was 1.5 s, too short even with upgrades; Long Phase +12% → +15% per stack; user, 2026-11-26). Weapons off like every other ghost (user, 2026-11-27), so its damage upgrades act after the phase, as Reaper's ability does: Phase Strike +10% per stack for 3 s after it (was during it) |
| Berserker Core | +100 shields | 3 kills in 4s (was 5, almost never reached; user, 2026-11-26) → weapon TimeScale +33%, 5s / 15s (was a 5 s cooldown, as long as the rage, so it stayed on; user, 2026-11-28). Quick Rage (Rare, 3 stacks): cooldown −12% per stack, down to about 9.6 s |
| Emergency Thrusters | +100 health | Hull damage → MaxSpeed and Thrust +50%, 3s / 12s (was shields broken, which never fired on Bulwark) |
| Chain Grappler (was Grapple Rig, then Hull Lock; renamed by the user, 2026-12-10 and 2026-12-11) | +10 ramming damage (user, 2026-12-11: "instead of that module boosting hulls, lets make it boost ramming damage"; was +100 health; paths +15, was +150 hull; Lock Overdrive +10% ramming damage, was max hull; Module bonus +3% ramming damage per pick, was max hull) | Chain lock (F2, the user's concept; was lifesteal and ram resistances, which repeated Bulwark's core upgrades, and an under-fire slowing pulse): a ram (not a clinch) chains the enemy, 4 s cooldown (user's pick over a per-enemy cooldown). A length of chain flies from the ship to it (user, 2026-12-11: like Jumping Chain's jumps), and loops of chain wind around it one after another for 0.5 s, loose and a little longer than the hull, going over it and behind it, then snap tight across it to its outline (user, 2026-12-11: a chain, not clamps, "only a visual change"; the upgrades' "Clamp" names became "Chain"), and it's locked for 1 s: anchored (`Anchored`) with thrust −100%, so nothing moves it, pushes included (user: "its clamped in place"), while its weapons keep firing. The lock deals no damage of its own (user, 2026-12-11: "remove base damage of a chain"; it crushed for 5% of max hull over the lock before, the user's pick over Exposed, Disrupted, or a repair for Bulwark): the crush moved to Spiked Chain (Epic, 2 stacks, 2% of max hull per second of lock per stack, user; Barbed Chain, its evolved form, 3 stacks; it replaced Chain Rush's fire rate). A ram that kills or meets purple shields doesn't use the cooldown. Chain Repairs repairs 1% of max hull per stack for each enemy chained (user, 2026-12-11: "every enemy chained heals", so paths that chain more heal more, "decrease base healing"; was 2% per ram that chains; the 1% is my pick): rams, Chain Field's catches, and Jumping Chain's jumps as the lock lands, and each tethered enemy (user: "it heals from all affected enemies"). Upgrades (F2, 2026-12-11; `Docs/Upgrades.md`): Duration upgrades (Durable Chains, was Long Lock; Titanium Chains, was Iron Lock) lengthen the lock and what lasts with it (Weak Point's exposure, Electrified Chain's shield shutdown, and Spiked Chain's damage, which follows the lock's length, so +25% duration is +25% damage; user, 2026-12-11: "chain duration upgrade should also increase damage proportionately. so the damage is over time"), but not the chain's 0.5 s closing (its look is timed to it) or effects that state their own length (Jamming Chains' jam). The lock and its add-ons are on-hit effects of the module, so Chain Field's blast (2 units from the ship's centre; 3 evolved) chains with all of them. Paths below |

Each ship module has 6-7 base upgrades (concrete stats, its cooldown and duration, and buff effects added to its buff) and an infinite upgrade on its main output. Its evolution paths, each with one Common evolution upgrade for the 4th slot (Tether's Echoing Pull is Epic, 2 stacks; user):

| Module | Path | Evolved: ×1.5 base values, plus |
|---|---|---|
| Armor Plating | Ram Plating | rams stun 0.5 s |
| | Spiked Armor | 40% of hull damage reflected to the attacker (`HullDamageReflection`) |
| | Reactive Armor | hull damage → repairs 8% of max hull over 2 s, cooldown 6 s |
| Shield Capacitor | Hardened Shields | purple shields |
| | Shield Burst | shields broken → a blast that pushes, stuns 1 s, and deals 2% of max hull, cooldown 8 s |
| | Charged Guns | weapon damage +15% while shields are up |
| Repair Nanites | Shield Nanites | shield trickle 1% of max/s |
| | Emergency Repair | regen ×3 below 40% hull |
| Salvage Processor | Refinery | 3 kills in 4 s (was 5, like Berserker Core) → scrap +100% for 5 s |
| | Recycler | each kill repairs 1% of max hull |
| Phase Shroud | Phase Walker | ghost 4 s (was 2) with weapons off, on hull hits only, cooldown 15 s. Its second trigger, on shields breaking, went (user, 2026-12-11): the hit that breaks the shields usually reaches the hull too, so they fired together or back to back |
| | Ambush | ghost 3 s like the base (was 1.5) with weapons off; after it, weapon damage +50% for 4 s (Deadly Ambush adds to that after-phase buff) |
| Berserker Core | Rampage | rage adds damage +25% and speed +25%, 6 s |
| | Unstoppable | purple shields during rage |
| Emergency Thrusters | Phase Thrusters | boost +80% and a 1 s ghost with weapons off (user, 2026-11-28: like every ghost) |
| | Battering Ram | during the boost, rams deal ×3 and stun 0.5 s |
| | Shockwave | the boost releases a blast that pushes and deals 2% of max hull |
| Chain Grappler (F2, 2026-12-11; no path deals damage; each path +15 ramming damage in place of the module's +10) | Electrified Chain (was Breach, renamed by the user, 2026-12-11) | the lock takes the enemy's shields offline (`ShieldsOffline`, the Disrupted debuff) for as long as it lasts (user, 2026-12-11: no longer 2 s after it); Lasting Shock (was Long Breach) +0.5 s per stack after the lock |
| | Tether (replaced Slingshot, a plain speed buff; user, 2026-12-11) | the lock also chains the 2 nearest enemies within 4 units of the locked one to it: each is pulled 1 unit in over 0.2 s once the chain reaches it (stopping 0.1 short of touching), then held within that distance until the lock ends (user: the hold ends with the lock, as Electrified Chain's shutdown does), or the locked enemy dies. Tethered enemies get no lock or add-ons, but count for Chain Repairs; a ship is held by one tether at a time; purple shields keep an enemy out. Echoing Pull (Epic, 2 stacks; replaced Long Tether's +0.5 s hold after the lock, user, 2026-12-11: "adds secondary pulls after the first one"): +1 pull of 0.5 units per stack, each starting 0.25 s after the one before (the user's pick of my options), so both echoes fit in a 1 s lock; the tether still ends with the lock |
| | Jumping Chain | when a lock ends, or the locked enemy dies first (from where it died), the chain jumps to the nearest enemy within 3 units and locks it as a ram would (closing, lock, add-ons); up to 2 jumps per chain, never to an enemy that chain held or one locked right now (user, 2026-12-11; replaced Chain Clamp, whose kill-readies-the-next-clamp was weak). Chain Field's locks jump too. Long Chain: reach +10% per stack |

## Content ideas

Ideas from the user for future content. Each says what the current code supports.

- **Level-scaled upgrades:** see "Upgrade power by rarity". Supported (`perLevel` on stat effects).
- **Support modules:** a weapon or upgrade that is weak alone but strengthens other modules: other weapons' damage or fire rate, the ability, or durability. Size its value as the bonus it gives the rest of the build, not its own DPS.
  - Supported for upgrades: an upgrade's effects may target any tag (`Weapon` covers all 7 weapons; also `ShipCore`, `Ability`, `Thruster`).
  - Supported for control: upgrades can grant weapons on-hit debuffs (`HitEffectsEffect`, see "Shields and damage types").
  - Not supported yet: a weapon granting stat effects just for being installed (ship modules can, through their effects), and "other weapons only" (a tag also matches the module that grants it). Not planned: the user prefers control over stat auras for support.
- **Knockback resistance by enemy rank:** purple shields on elites and bosses block knockback until they break, and heavy enemies also resist it (`KnockbackResistance`, see "Weapon base values" → "Knockback").
- **Volley Fire** (Yamato core Legendary, user idea 2026-11-22): all weapons fire only together, so the ship fires at its slowest weapon's rate and its shortest weapon's range, in exchange for weapon damage and maybe some fire rate. Not supported yet: weapons fire on their own timers, with no shared trigger or range. Needs a synchronised-fire mechanic (a core flag that weapons read, or a coordinator), then values per the rarity budget. Planned in F2 with Yamato's core upgrades (user, 2026-12-02: Yamato's core focuses on weapon support).
- **Step-like enemy scaling** (user idea 2026-11-22): within a sector, M climbs only part of the way to the next sector's key (for example to 1.5× when the next key is 2×), then jumps to the key at the sector change. The end of a sector stays harder than its start, and entering a new sector feels like a spike. Supported with a small change to `EnemySpawnController.EnemyMultiplier` (an in-sector share of the step) and the balance model. Planned in block F's difficulty ramp (`F-tuning.md` → "2a").
- **Fire Control** (ship module, user idea 2026-11-26): weapon fire rate or damage, and aiming weapons lead their target, shooting ahead of a fast enemy so the shot meets it; maybe more bonuses. The stat part is supported (`PassiveEffects`). Leading isn't: `WeaponModule.AimAt` aims at the target's current position. Needs a weapon stat (a `BoolStat`) and an intercept from the target's velocity and the projectile speed in `AimAt`; only weapons that aim and fire projectiles use it. Later (`Assets/ToDo.md`).
- **Arc Bolt as a player weapon** (user, 2026-11-26): the Coil's electric projectile (energy damage, fired straight ahead; it looks like a small Ball Lightning centre, without bolts or glow, and shocks the hull it hits) could become a weapon of its own later, between Tesla (never misses, chains) and Railgun (a skill shot). The enemy version is a `ProjectileModule` with its own definition in `Resources/Data/EnemyModules`; a player version needs a `WeaponDefinition` in `Resources/Weapons`, upgrades, and evolution paths. Later (`Assets/ToDo.md`).
- **Berserker Core streak upgrade** (user, 2026-11-26): an upgrade that lowers the rage's kill count from 3 to 2. Not supported yet: a condition's numbers are fixed in the prefab, and upgrades only reach stats. Needs `KillStreakCondition` to read its count from a stat on the module. Later (`Assets/ToDo.md`).
- **Speed-scaled damage** (user idea, 2026-11-28): an upgrade whose damage bonus depends on how fast the ship was moving when it fired: more damage while fast for fast, fragile builds, or while slow (nearly still) for slow, durable ones. It defines builds rather than scaling them, so it belongs to the upgrade redesign. The slow version is supported (F2): the fired-slowly hit condition, fixed when fired (see "Damage that depends on how you hit"); first use the Railgun's Steady Aim. The fast version needs a mirrored condition, added with its first upgrade.
- **Long-range special effects** (user, 2026-12-08): reward long shots with effects, not only more damage, such as the Railgun's Far Shot (disrupts shields from 6+ units). Supported (F2): a `HitEffectsEffect` can carry a hit condition, `FiredBeyondCondition` for long shots.
- **Flamethrower** (user idea, 2026-11-28): a short-range weapon with explosive damage (weak against shields, strong against hull; the user suggests renaming that damage type, for example to Thermal, since it would cover fire as well as blasts). Evolutions: **Plasma Cutter** (a focused stream against one target) and **Flame Path** (leaves a trail of burning ground that hurts enemies inside). Some existing enemies could use it. Not supported yet: no weapon fires a continuous cone. Needs a new weapon module (a short cone that hits every enemy inside on a tick, like a beam that sweeps) and its look; Flame Path can reuse `HazardZone` (the Nuke's and the Cinder's burning ground) along the ship's path. The damage type is only the multipliers on each weapon (`ShieldDamageMultiplier` 0.5, `HPDamageMultiplier` 1.5), plus the `Explosive` tag the Reaper's backstab and some upgrades target, so a rename touches the tag and the docs. Later (`Assets/ToDo.md`).
- **Cheat Death** (user idea, 2026-11-27): a Phase Shroud evolution path or Legendary upgrade that triggers on a lethal hit instead of hull damage: the ship survives it and gets powerful buffs to recover. Later (`Assets/ToDo.md`), with Phase Shroud's redesign. Since 2026-12-09 every ship gets a cheat-death core Legendary of its own (see "Module structure" → ShipCore). The lethal-hit trigger came with Bulwark's Unbreakable in F2 (`TriggerEffect` in `LethalHit` mode), and each ship's version follows with its core. A Phase Shroud path can hold one the same way, as a trigger in its passive effects.
- **Harpoon** (user, 2026-12-09, on the Grapple Rig's first proposal): hooks an enemy and pulls. "Fun idea", but to be usable it must either be player-activated (only abilities are, so no) or give a brief invincibility, so the movement doesn't make the player an easy target. As a Legendary upgrade or a separate module. Not supported yet: nothing pulls a ship. Later (`Assets/ToDo.md`).
- **Point-defense weapon:** shoots down enemy missiles (Harbringer, Mites). Not supported yet: projectiles can't be hit. Later.
- **Hittable things that aren't ships** (user, 2026-12-16): asteroids, projectiles that can be destroyed, and the like, with knockback, hull, and maybe shields (or none). `IHittable` is back since F2 for them (user: "having it just makes the code cleaner imo"), as the shared part of anything that can be hit (user: "that would just mean that asteroids would also have hull, shields (those would probably be zero) and would accept debuffs. hit conditions then can just read IHittable instead of a Ship."). Hitters, rams, hit conditions, and targeting then read it. The things themselves come later.
- **Run statistics:** every run is saved as a record (waves, damage dealt and taken, drafts with every option offered, final build), and `Docs/run_report.py` summarises them. A run statistics screen and run history in the UI read the same records. Players' records may later be collected for balancing.
- **Evolution paths differ in role, not only in size:** for example Minigun is raw damage (much faster fire, weaker shots) and Vacuum Cannon is crowd control (strong knockback, splash, weaker shots). A utility path can trade damage for control.
