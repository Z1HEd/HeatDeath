# Heat Death: design document

The game's intent: setting, structure, ships, weapons, modules, enemies, and sectors. Design only: what's built and what's left is tracked in `Assets/ToDo.md` and `Docs/Plans/`. Numbers and balance rules live in `Docs/Balance.md`; how the code works is in `CLAUDE.md`. Converted from `Assets/Docs.docx` (Russian) on 2026-11-23 and brought up to date with the game; the corrections are listed at the end.

## Overview

- **Genre:** roguelike shooter, in portrait, in waves.
- **Theme:** space, the heat death of the universe, a fight for resources and energy.
- **Name:** Heat Death.
- **Engine:** Unity 6 (`6000.4.1f1`), URP, the Input System, UI Toolkit.
- **Platforms:** phones first (Android, iOS), in portrait: any screen from 9:16 to 9:21 is used whole, others get black bars. Desktop builds (Windows, macOS, Linux) are for testing.

## Story

The player flies a spaceship in the far future, when most stars have died or turned into red dwarfs and the planets have been swallowed or destroyed. Only lone ships and stations remain, drifting through space or orbiting black holes and dying stars. The universe is running out of resources and energy, and the only way to get them is to destroy enemies: a swarm of AI that has gone out of control. The player's goal is to survive as long as possible, collecting resources and upgrading their ship.

## Gameplay

- The ship follows the player's finger or mouse while it's held down. The ship's ability is the only active control, on a HUD button (Space on desktop).
- Enemies fly in from the top of the screen in waves. A run crosses 5 sectors in random order, each 8-10 short waves ending in a boss wave, then endless mode, where sectors repeat and keep scaling.
- Destroyed enemies give **scrap**, which levels the ship up. Every level opens a draft of 3 options.
- The ship holds up to 9 modules: 4 weapons, 4 ship modules, and its core (everything the ship comes with: hull, thruster, ability). The first weapon is drafted at the start of the run, more at levels 10, 30, and 45; ship modules at levels 5, 20, 35, and 50; every other level drafts an upgrade.
- Upgrades belong to one module each. Every module has 3 upgrade slots; filling them with fully stacked upgrades lets a weapon or ship module **evolve** along one of its paths into a stronger version with a 4th slot and an endless (infinite) upgrade. The ship's core evolves too, turning the whole ship into an evolved version.
- 7 base weapons, each with 2-4 evolutions.
- The goal is to survive as long as possible: clear all 5 sectors, then go as deep into endless mode as you can.
- Every run is saved as a record (waves, damage dealt and taken, drafts, final build), for run statistics and run history.

## Requirements

### Functional

- Ship control with the mouse or a finger.
- A draft of 3 of the 5 starting ships.
- Enemies with distinct behaviours.
- Hull and shields: shields recharge after a short time without damage; the hull regenerates only through a ship's own regen, ship modules, and upgrades.
- Scrap and levels.
- Weapon drafts at the start and at levels 10, 30, 45; ship-module drafts at levels 5, 20, 35, 50.
- Upgrade drafts on every other level. Upgrades for the core, weapons, and ship modules; stackable up to a limit; 4 rarities (Common, Rare, Epic, Legendary); evolution.
- The game pauses during drafts, and can be paused at any moment.
- A statistics screen: damage per weapon, healing to shields and hull from weapons and modules, damage taken per enemy type.
- The last runs in the main menu, with their statistics.
- Save and continue the current run.
- Boss fights: a boss wave ends every sector, with its own mechanics (escorts released as the boss loses hull, purple shields that block control) and big rewards. No saving during a boss fight.
- Death: a death animation (the camera zooms in, the ship explodes), then the run end screen.

### Non-functional

- **Interface:** convenient and pleasant.
- **Performance:** a weak phone must keep up, even in the busiest moments.
- **Difficulty:** the difficulty curve should feel smooth, never running ahead of or falling behind the player's growth.
- **Balance and replayability:** different strategies should be balanced, so the player wants to play again and try other builds and combinations.

## Content

### Player ships

Values are in `Docs/Balance.md` → "Ship base values".

1. **Flash:** a mobile, evasive ship. Fragile, but very fast and comfortable for aggressive manoeuvres. Built in: weapons fire faster. Ability, **Overdrive**: speed ×2 and fire rate ×1.5 for a while. It never gives shields: Flash stays fragile.
2. **Bulwark:** a heavy armoured ship and the ramming specialist. A burst thruster instead of a regular one, a big hull with no shields and steady hull regen, double ramming damage. Built in: resists knockback and rams, and takes less damage. Ability, **Flawless Defence**: invincible, with stronger rams, for a while.
3. **Yamato:** overwhelming firepower, the beginner-friendly ship. Medium speed, a solid hull, an extra turret. Passive, **Flagship Turrets**: the first weapon is duplicated, and the copy evolves with it.
4. **Thunder:** a light, high-tech ship. Fast, with strong shields that always trickle back and stronger electric weapons (Laser, Tesla). Ability, **EMP**: stuns every enemy within its blast for a while.
5. **Reaper:** a stealthy assassin. Fast and deadly from behind (backstab), with less hull, built around its ability. Ability, **Ghost**: briefly intangible and untargetable, its weapons off and slowed, repairing hull and refilling shields at once; afterwards a burst of weapon damage and fire rate.

### Weapons

Damage types: **kinetic** (Cannon, Shotgun, Railgun) hits shields and hull alike; **explosive** (Missile, Mines) is weak against shields and strong against hull; **energy** (Laser, Tesla) is strong against shields and weaker against hull. Evolutions keep their weapon's type. Every weapon aims at enemies in its range unless noted.

- **Cannon:** a simple gun firing at the closest enemy.
  - **Minigun:** fires much faster with weaker shots, at a shorter range. Raw damage.
  - **Vacuum Cannon:** a slow shell that bursts in a blast, pushing enemies away. Crowd control.
- **Shotgun:** fires a spread of pellets at the closest enemy.
  - **Eradicator:** a fast-firing shotgun, the Shotgun's Minigun.
  - **Octuple Shotgun:** eight weaker shotguns firing in every direction.
- **Missile:** fires a homing missile that explodes on impact.
  - **Rocket Swarm:** many small, fast rockets.
  - **Nuke:** rarely fires one bomb with huge damage, leaving a toxic zone that hurts enemies only.
  - **Black Hole:** a slow missile opens a black hole that pulls enemies together, crushes them, and collapses in a blast.
- **Railgun:** rarely fires a very fast shot straight ahead that pierces enemies; upgrades pierce more.
  - **Particle Accelerator:** faster shots that pierce every enemy in their line.
  - **Behemoth Rifle:** a huge, slow shot with strong knockback and extra damage from the target's max hull.
- **Laser:** fires a beam straight ahead for a second every three (longer beams can keep it always on); the beam stays on the gun, sweeping as the ship moves, and burns everything in it over and over, so an enemy held in it takes far more than one it only crosses. Built for debuffs across the map (Prism), raw damage against shields (Void Beam), hunting shielded heavies (Seeker Beam), or a long beam held on one enemy.
  - **Prism:** three beams in a fixed fan straight ahead, in rainbow colours.
  - **Void Beam:** a stronger beam that ignores shields.
  - **Seeker Beam:** a gold beam whose gun slowly turns toward the most shielded enemy nearby and stays on it.
- **Tesla:** medium fire rate; a bolt jumps between several enemies; strong against shields.
  - **Shock Field:** an EMP-like blast around the ship that stops everything in range and slows it.
  - **Thunder Spear:** locks onto the enemy with the most max shields and keeps striking it in quick, weak bolts until it dies or leaves range, jamming its weapons.
- **Mines:** drops mines that explode in an area when enemies come close; a limited number at once.
  - **Multicharge Mines:** each mine explodes again and again, rearming after each blast, until a new one replaces it.
  - **Nanite Bombs:** mines that leave nanites that deal damage over time.
  - **Orbital Mines:** mines that circle the ship and go off when an enemy touches them, for flying close.

### Ship modules

Drafted, mostly passive, some with buffs that trigger on their own. The player never activates a ship module: the ship's ability stays the only active control, since the HUD and phone controls are full. Each has upgrades and 1-3 evolution paths.

- **Armor Plating:** the hull module, with rams as one side of it. More hull and ramming damage, and upgrades that make a big hull worth more: it hardens under fire, takes the edge off huge hits, turns shields into hull, or drives the guns. Evolved, it rams harder (Ram Plating), deals the damage it takes back (Spiked Armor), or repairs itself when hit (Reactive Armor).
- **Shield Capacitor:** more shields that recharge faster.
- **Repair Nanites:** nanites repair the hull all the time, even under fire, and faster the more hurt it is. Evolved, they repair the shields instead (Shield Nanites), bring the ship back from the brink (Emergency Repair), or swarm over the enemies around it (Nanite Cloud).
- **Salvage Processor:** more scrap, at the cost of a defensive slot.
- **Phase Shroud:** gets the ship out of trouble. When the hull is hit, it phases out briefly, untouchable but with its weapons off, and comes back in better shape. Evolved, it flies through enemies and leaves them jammed (Phase Walker), or comes back with stronger guns (Ambush).
- **Berserker Core:** the kill-streak module, for builds that clear waves fast. A few quick kills start a rage: the ship and its guns glow red, its outline beating like a heart, faster as the rage runs out, and its weapons hit harder. Evolved, it lives off longer rages (Rampage) or off purple shields while it rages (Shielded Rage).
- **Chain Grappler:** the ram build's module. Harder rams, and a ram flings a chain at the enemy every few seconds: loops of chain wind around it one after another and snap tight across the hull, locking it in place for a moment, so the ship can get away or line up the next ram.

**Ideas for active modules** (from the first draft, not player modules: candidates for enemy abilities or triggered ship-module buffs):
- **Warp Drive:** teleports a short distance; upgrades add invulnerability and shield recovery after the jump.
- **Burst Thruster:** a fast directional dash that keeps momentum.
- **Phase Shunt:** brief intangibility, passing through enemies and shots.
- **Cloak:** temporary invisibility, breaking enemy target locks.
- **Decoy:** drops a fake ship, splitting enemy fire, especially against missiles and snipers.
- **Jammer:** disrupts targeting and homing in a radius.
- **Countermeasure:** a short pulse that destroys or weakens incoming shots.
- **Overdrive:** movement and fire rate up for a while.
- **Drift Brake:** instantly kills momentum and tightens control.

### Enemies and sectors

All 5 sectors have the same base difficulty, since their order is random; difficulty comes from how far into the run a sector is. Each has 8-10 waves and a boss wave. Sectors can lean one way: Outer Belt is mostly unshielded, so explosives shine there; shield-heavy sectors reward energy weapons. Enemies use the player's weapons and modules, with their own values. Ideas that don't fit the game's systems get reworked or cut, and an enemy's role may shift to fit its sector (user, 2026-11-23).

#### Enemy behaviour

One movement model, set per enemy (user, 2026-11-23). Every ship stays inside the game area: it picks its spot within the area rather than pressing against the edge.
- **Band:** the distance it keeps from the player: near (about 2-3.5 units), mid (4-6), or long (7-9).
- **Side:** anywhere around the player, right above it, or at the top. Missile carriers hold the far edge of their band right above the player. Long-range enemies whose shots fly straight down (railguns, lasers, Arc Bolts, Ball Lightning) stay at the top of the screen whatever the distance, and only move sideways to stay over the player (user, 2026-11-27: depending on distance, they rarely lined up). Several hold different rows so they don't stack.
- **Attitude** when the player comes inside its band:
  - **evasive:** backs off (fragile shooters);
  - **steady:** holds its ground, so the player can ram it and it rams back on contact (heavy ships);
  - **lunge:** charges through the player on a cooldown, then returns to its band (pursuers);
  - **rammer:** its band is 0, so it always closes in.
- **Cycle:** the band can change over time, near then far and back. With a burst thruster, each change is a dash.
- **Wander:** every ship drifts a little, so none sits perfectly still. An erratic enemy simply wanders a lot.
- **Crowd:** how it flies among its allies (user, 2026-11-24). Every ship keeps a little spacing from all of them, so enemies don't fly into each other; on top of that it swarms together with them, spreads out from them, or does neither. A swarm can be limited to its own kind (packs of Darts, clouds of drones). Clumped enemies make explosives stronger, spread ones make them weaker.

Bosses add their own patterns on top.

#### Enemy abilities

Enemies use the same parts as the player's ship modules: an effect, blast, or link that starts on a condition (under fire, low hull, or on a timer: some seconds after the ship appears, then every so often) and lasts a few seconds.
- **Overdrive and burnout:** a power phase followed by a weak phase.
- **Cloak / Phase Shunt:** briefly intangible and untargetable, weapons off.
- **Anchor:** stops dead and aims for a few seconds, a targeting line showing where the shot will go, then fires one heavy shot. Its railgun fires only after an aim, never on its own (user, 2026-11-26), so the shot is always telegraphed.
- **Jammer:** a pulse that jams the player's weapons.
- **Support links:** a Tesla-like weapon that targets allies and carries buffs instead of damage, drawn as golden arcs.
- **Drone launchers:** a weapon that launches small, weak ships instead of missiles. Drones give no scrap, outlive their carrier, and must be destroyed before the wave ends. A launcher keeps many alive at once. Three kinds: exploding (dies on its first hit), ramming, and shooting (a small cannon).

Cut as not fitting the game: destroying the player's shots, breaking targeting and homing (the Jammer jams instead), decoys, and covering allies (a Ward parks between the player and the shooters above instead).

#### Outer Belt

Mostly unshielded, so explosives shine. Stats are relative to each other; the numbers are in the prefabs and `Docs/Balance.md`.

| Ship | Characteristic | Stats | Special abilities / buffs |
|---|---|---|---|
| Scout | Baseline shooter. Mid band, any side, evasive. | Low hull, low shields, slow. Cannon. | — |
| Dart | Fast harasser. Mid band, evasive, erratic. | Very low hull, no shields, fast. Cannon. | — |
| Skiff | Punishes approaches: holds the edge of its shotgun's reach and doesn't flee (steady). | Low hull, no shields, fast. Shotgun. | — |
| Mite | Background pressure. Long band, above the player, evasive. | Very low hull, no shields. Missile, never strong enough to one-shot. | — |
| Striker (mini-boss) | Pursuer. Near↔mid cycle, dashing at each change; lunges. | Medium hull, medium shields; burst thruster. Minigun in bursts (1.5 s on, 3 s off), so its stream doesn't keep the player's shields from recharging. | Some knockback resistance |
| Breaker (mini-boss) | Heavy brawler. Mid band, steady. | High hull, medium shields, slow. Shotgun + Cannon. | Knockback resistance |
| Harbringer (boss) | Steady pressure from above, broken by power phases. Mid-long band, above, steady. | Very high hull and shields, slow. Cannons + Missile. | Purple shields; knockback resistance. Every ~15 s: **Overdrive** (5 s of speed and fire rate, its engine fire changes colour), then **burnout** (5 s with its weapons jammed, the jam look and a smoking engine): the player's opening. Escorts arrive as it loses hull. |

#### Iron Reach: heavy military industry

Slow ships with a lot of hull and few shields; heavy ones resist knockback.

| Ship | Characteristic | Stats | Special abilities / buffs |
|---|---|---|---|
| Hull | Slow wall of hull. Mid band, steady. | Very high hull, low shields, slow. Cannon. | Knockback resistance |
| Hammer | Rammer: always closes in and clinches, dashing at the player in bursts and drifting slowly between them. | High hull, no shields; burst thruster. No weapon; high ram damage. | Knockback and ram resistance |
| Coil | Long-range shield breaker. Long band, above the player, evasive. | Medium hull, low shields. Arc Bolt: crackling electric shots fired straight down, strong against shields, that the player can dodge (user, 2026-11-26: an enemy Tesla never misses, so shields never recharged). | — |
| Spear | Sniper. Long band, right above the player, so its shot comes straight down. | Low hull, low shields. Railgun. | — |
| Warden (mini-boss) | Heavy sniper. Long band, above. | High hull, medium shields, purple shields, slow. Railgun. | **Anchor** every few seconds: its engines cut out and a red targeting line runs down along the coming shot, so the player can sidestep it; then one heavy railgun shot. It fires only after anchoring. |
| Cinder (mini-boss) | Industrial bombardier. Mid-long band, steady. | High hull, medium shields, purple shields. Heavy, slow shells that leave burning slag, which hurts the player inside it. | **Phase Shunt** under fire: briefly intangible and untargetable, weapons off; it slips through, then bombards again. |
| Dreadnought (boss) | Pure firepower from above. Long band, steady. | Very high hull, high shields, slow. Particle Accelerator + 2× Cannon. | Purple shields; knockback resistance. **Broadside** every ~10 s: engines cut, the Particle Accelerator aims along a red targeting line, then fires one very heavy shot; it fires only after a broadside. Its cannons keep firing as usual throughout. |

#### Storm Verge: chaos and electricity

Shield-heavy, erratic ships with electric weapons. No enemy carries a weapon that never misses (user, 2026-11-26: an enemy Tesla drained the player's shields with no way to dodge it): the electric weapons here fire straight ahead (Arc Bolt, Ball Lightning, Laser), or hit around the ship (Shock Field), so moving always helps. Each ship's weapon follows its sprite (user, 2026-11-27).

| Ship | Characteristic | Stats | Special abilities / buffs |
|---|---|---|---|
| Tick | Fast harasser (a triangular, fast-looking sprite). Mid band above the player, erratic: its bolts rain down as it drifts. | Low hull, medium shields, fast. Arc Bolt, straight down. | — |
| Zap | Breaks the player's rhythm (two horns, aggressive). Long band above, erratic. | Low hull, medium shields. Ball Lightning. | Its orbs can **slow** or **jam** the player. |
| Bolt | Heavy brawler (a thick sprite). Near band, steady. | Medium hull, medium shields; some knockback resistance. Minigun. | — |
| Shade | Stealthy assassin (user: "the name suggests a stealthy assassin with a ghost ability"). Near band, lunges. | Medium hull, medium shields, fast. Shotgun. | **Cloak** on a timer: intangible and untargetable with its weapons off, then a burst of extra damage when it reappears, like the player's Ambush. |
| Storm (mini-boss) | Area control. Close band, steady: closes in and wants the player inside its field. | Medium hull, high shields. Shock Field. | Purple shields; Shock Field **stuns** around it (user: keep the stun). |
| Pike (mini-boss) | Laser sniper. Long band, right above the player; dashes to reposition. | Medium hull, high shields; burst thruster. Laser. | Purple shields; **aims** like the Warden (engines cut, red targeting line), then fires one beam that burns and jams the player while it stays in it. |
| Tempest (boss) | A long-range boss that wreaks havoc from the top of the screen (user, 2026-11-27). | High hull, very high shields. Ball Lightning + 2 Arc Bolters + Laser (user). | Purple shields; aimed laser shots like the Pike's, but it keeps moving while it aims, so the pressure never lets up. No EMP (user, 2026-11-28: removed after playtests). Sprite `Temple(Boss).png`. |

**Ball Lightning** (a third Tesla evolution, for players too): a long-range sniper for crowd control. It doesn't aim: it fires an orb of lightning straight ahead that flies fast while nothing is near it, and slows to a crawl while it strikes the enemies around it, lingering on a group before flying on. Its strikes can slow (user, 2026-11-24).

#### Aegis Sector: defense network

Ships that protect each other; killing the support ships first is the sector's puzzle.

| Ship | Characteristic | Stats | Special abilities / buffs |
|---|---|---|---|
| Aegis | Resource drain, little threat alone. Mid band, evasive. | Low hull, high shields. Tesla. | — |
| Ward | Support. Near band above the player, steady: it also parks between the player and the shooters. | Medium hull, high shields, slow. Support link. | Links up to 3 nearby allies with golden arcs every few seconds; linked allies recharge shields fast. |
| Spark | Fast shield breaker, hard to finish. Erratic. | Low hull, medium shields, fast. Tesla. | At low hull it phases out and darts away. |
| Shell | Shield sponge. Mid band. | Very low hull, very high shields. Cannon. | Reflects part of the shield damage it takes. |
| Sentinel (mini-boss) | Controller. Mid band. | Medium hull, high shields. Tesla + support link. | Its links give allies purple shields for a few seconds; a **Jammer** pulse. |
| Vanguard (mini-boss) | Shield-ignoring striker. Far↔near cycle, above. | Medium hull, high shields. Void Beam. | **Cloak** on a timer. |
| Bastion (boss) | Defensive fortress. Long band, above, steady. | High hull, very high shields. Void Beam + Tesla. | Purple shields; every so often a reflective shell that returns damage and resists explosives, punishing missile builds and burst fire. |

#### Hive Drift: the swarm

Masses of weak ships, mines, and missiles.

| Ship | Characteristic | Stats | Special abilities / buffs |
|---|---|---|---|
| Gnaw | Close pursuer, dangerous point-blank. Near band, lunges. | Low hull, no shields, fast. Shotgun. | — |
| Flicker | Nuisance. Mid band, very erratic. | Very low hull, no shields, fast. Cannon. | — |
| Wisp | Herds the player while others close in. Long band, above, evasive. | Low hull, low shields. Missile. | — |
| Sapper | Minelayer: circles the player at close range. | Low hull, low shields. Mines. | — |
| Brood (mini-boss) | Rocket artillery. Long band, above. | Medium hull, medium shields. Rocket Swarm. | — |
| Seeder (mini-boss) | Drone carrier. Near↔far cycle, dashing at each change. | Medium hull, medium shields; burst thruster. Drone launcher. | Releases drones. |
| Nest (boss) | Swarm mother. Long band, steady. | Very high hull, high shields. Drone launchers + Rocket Swarm. | Purple shields; swarms of drones of all three kinds; **Cloak** on a timer. |
| Drones | Very weak swarm ships, many alive per launcher. | Tiny hull, no shields. Three kinds: exploding (dies on its first hit), ramming (closes in and clinches), shooting (a small cannon). | Give no scrap, outlive their carrier, and must be destroyed before the wave ends. |

## Corrections from Docs.docx

Review these, then delete this section.

- Engine: Godot 4.6.1 → Unity 6. Platforms: Windows first and Android required → phones first, in portrait; desktop for testing. Genre: "runner" → wave shooter in portrait. Name settled as Heat Death.
- Enemies come from the top, not the right. The currency "antimatter" → scrap, which is the XP, not a separate currency.
- Drafts: 4 options → 3. Weapons at levels 1, 5, 10, 20 (and 1, 5, 15, 25 in the requirements) → the start and 10, 30, 45. Modules at 5, 25, 40, 60, 80 → 5, 20, 35, 50. 3 rarities → 4. Added slots, evolution, and infinite upgrades; the doc's "upgrade from a fully upgraded weapon" is now evolution.
- 12-16 weapons → 21 (7 + 14 evolutions). 3 starting ships → a draft of 3 of 5.
- Goal "collect as much antimatter as possible" → survive: 5 sectors, then endless.
- Shields "always regenerate" and hull "only from repair kits dropped by enemies" → shields recharge after a delay; the hull regenerates through per-ship regen, modules, and upgrades; no repair kits.
- Added the death animation (user, 2026-11-22). Dev status (what's built, sprites) stays out of this file (user): it's in `Assets/ToDo.md`.
- Flash's Overdrive no longer restores shields. Bulwark has no shields (the doc said more shields). Reaper's ability is called Ghost (the doc: "One with the Void"); its details match.
- Missile: fires straight and can be shot down, homing as an upgrade → always homes; shots can't be hit. Railgun: aims within 15-45° → fires straight ahead. Particle Accelerator: infinite pierce → pierces 5 → infinite again (F2, once Piercing Rounds went). Behemoth Rifle: extra damage from the target's hull → from its max hull, plus strong knockback. Prism: aims within 45° → a fixed fan straight ahead. Shock Field: "rarely strikes and stuns everything around" → an EMP-like blast with weaker pulses. Thunder Spear: constantly stuns → jams. Nuke's zone: toxic for everyone → enemies only. Added damage types.
- Modules: the doc's active modules → the 8 drafted passive or triggered ship modules; the active ideas kept as candidates for enemy abilities or triggered buffs.
- Outer Belt: Striker's Minigun → Cannon. Harbinger → Harbringer (the project's spelling). Added sector rules and Iron Reach's and Storm Verge's identities (user, 2026-11-22). Rosters reworked with the user (2026-11-23): the behaviour model and enemy abilities; Striker and Tick get Minigun; Warden's Drift Brake → Anchor; Cinder → a bombardier; Bolt and Tempest get Ball Lightning (a new Tesla path); Aegis → a defense network with support links; Hive Drift's Mite → Sapper; Seeder → a drone carrier; Nest → drones instead of the Nuke; cut: destroying shots, breaking targeting, decoys, covering allies.
