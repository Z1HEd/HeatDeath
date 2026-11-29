# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

HeatDeath is a 2D roguelike space combat game built in Unity 6 (`6000.4.1f1`) with URP, the Input System, and UI Toolkit. It has one scene, `Assets/Scenes/SampleScene.unity`.

The code and assets are the source of truth. `README.md` describes the intended game, so verify against the project before relying on it. `Docs/Design.md` holds the design notes (setting, ships, weapons, modules, enemy rosters and sector identities). `Assets/ToDo.md` is the user's personal roadmap; it's gitignored, and it should stay current when work it lists is finished.

Balance targets (level curve, enemy scaling, module and upgrade budgets) are in `Docs/Balance.md`. The work in progress is planned in `Docs/Plans/ModulesAndBalance/`: start with its `README.md`, then the brief for your block. `Docs/Plans/` holds temporary plans and is gitignored, so anything that should last goes into `Docs/Balance.md` or this file.

Current state: 5 ships, 7 weapons with 2 evolution paths each so far (all 21 playable; a weapon may get up to 4), 8 ship modules, and three playable sectors, Outer Belt, Iron Reach, and Storm Verge. Aegis Sector and Hive Drift are designed, with sprites for some of their enemies. Every weapon has its upgrade set (base upgrades, Legendaries, evolution upgrades, and an infinite upgrade); the core has upgrades for every ship and for each ship, and every ship module but the newest has base upgrades, an infinite upgrade, and 1-3 evolution paths (Grapple Rig, the ram-build module, has only its base features so far). Shields recharge after a delay, purple shields block control, and weapons have damage types and on-hit debuffs, each with its own look on the ship. Every run is saved as a JSON record when it ends (`RunRecorder`), and `Docs/run_report.py` summarises the records. When the player dies, the game freezes with "Run over" until a tap restarts it (a stopgap). Run saving (continuing a run), a run statistics screen, core evolution, a main menu, and the game-over flow (death animation, run end screen) are not implemented yet.

Terminology: "scrap" is the in-game name for XP, not a separate currency. The 21 weapons are the 7 base weapons plus their evolution paths (2 each so far; up to 4 per weapon).

## Rules

Unity assets (prefabs, scenes, ScriptableObject `.asset` files, materials, `.meta` files, and similar) may be edited directly. Give every new asset, prefab, and folder a `.meta` with a fresh unique GUID. The user may have `SampleScene` open in the editor, where saving overwrites scene edits made on disk, so say whenever you change the scene.

The user reviews every code change in batches. Split big refactors into separate logical batches, ideally no more than 100 changed lines each. Work through a whole batch without stopping, then stop editing until the user approves it.

When the user brings up a new idea for later:
1. Note it where future content work will find it: `Docs/Balance.md` for balance and content rules, the matching brief in `Docs/Plans/` for planned work.
2. Check whether the current code supports it.
3. If it doesn't, decide by how it relates to the current task. Do it now if it's small and part of the current work. Add it to the current plan as a batch if it belongs to the current block. Otherwise, add it to the matching later plan and to `Assets/ToDo.md`. Say which you chose.

Git belongs to the user: staged changes are the ones they approved, unstaged ones are up for review. Never stage, unstage, or commit, and ask before any other change to git state. `git mv` stages, so move files without it.

## Commands

`dotnet` is not installed and `Assembly-CSharp.csproj` is generated and gitignored, so compile through Unity. Headless Unity refuses to run while the project is open in the editor.

```bash
# Compile check: exits non-zero on failure; look for "error CS" in the log
~/Unity/Hub/Editor/6000.4.1f1/Editor/Unity -batchmode -nographics -quit -projectPath . -logFile /tmp/unity.log
```

Dev shortcuts work in the editor and in development builds. `Assets/Scripts/Dev/DevShortcuts.cs` installs itself at startup, so the scene doesn't contain it, and logs the key list once:

- F1: gain one level. F2: gain five. Each level opens its draft as usual, but levels gained before the ship draft open none.
- F3: skip the current wave without rewards and start the next one at once. During the pause between waves, it starts the upcoming wave at once.
- F4: toggle the player's invincibility and knockback immunity.
- F5-F10: jump to the start of sector 1-6, removing current enemies without rewards. Enemy scaling then uses that sector's run progress; past the sector list it's endless mode.
- F11: open a ship-module draft at once.
- F12: open a weapon draft at once.

In the editor and development builds, each cleared wave also logs `[Stats]`, printed by `RunRecorder` from the wave's record: damage dealt per source (damage, DPS, shields and hull, kills) and damage the player took, in total and per attacker (enemy and its weapon or ramming). Skipped waves don't log.

Run records (see "Run records" under "Run flow") are summarised by:

```bash
# Runs by ship, where runs died and what killed them, DPS per source by run progress,
# damage taken per attacker, pick rates. Leaves out runs that used dev shortcuts unless --all.
python3 Docs/run_report.py [folder] [--all] [--commit PREFIX] [--ship NAME]
```

`Docs/Upgrades.md` lists every upgrade by module and role, with its rarity, max stacks, description, and effects as stats and tags. Read it instead of the upgrade assets. It's generated, so rerun the script after changing upgrades, evolution paths, or module definitions:

```bash
python3 Docs/upgrade_list.py
```

There are no tests yet and no `.asmdef` files; all scripts compile into `Assembly-CSharp`. `com.unity.test-framework` is installed, so tests would need a test assembly first. Then run them with:

```bash
~/Unity/Hub/Editor/6000.4.1f1/Editor/Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults /tmp/results.xml -testFilter <TestName>
```

Gameplay can only be checked by running the scene in the editor.

## Architecture

### Ships are assembled from modules

`Ship` (subclassed by `Player` and `Enemy`) requires three manager components: `ModuleManager`, `EffectManager`, and `UpgradeManager`. All behaviour lives in `ModuleBase` subclasses (core, weapons, movement, abilities) found on the ship or its children. Modules register with `ModuleManager` in `Start`.

`ShipCoreModule` holds health and shields, and builds the hits for ramming: `RamHit` on first contact, its damage scaled by the closing speed (`Hit.DamageScale` = speed ÷ `ramFullDamageSpeed`; push and on-hit effects in full), and `ClinchHit` every `clinchInterval` while the ships stay in contact (`Ship.OnCollisionStay2D`): a share of a ram's damage, with no push and no on-hit effects. All damage is a `Hit` value (`Assets/Scripts/Damage`) that the attacker builds and hands to the target: `IHittable.TakeHit(in Hit)` → `ShipCoreModule.ApplyDamage`. `Ship.TakeHit` always runs damage, death, flash, on-hit effects, then knockback, and returns the `DamageTaken`.

### Shields and damage

The rules and numbers are in `Docs/Balance.md` → "Shields and damage types".

- **Damage types** are the hitter's `ShieldDamageMultiplier` and `HPDamageMultiplier`, set per weapon prefab. Every weapon's damage stats (damage, shield and hull multipliers, backstab, knockback) live in `WeaponModule`, under "Damage". Shields absorb damage first; a shield multiplier of 0 or less sends all damage to the hull (shield bypass). `ShieldsOffline` on the target's core (the Disrupted debuff) does the same for every hit and stops shield recharge; anything that depends on shields being up reads `ActiveShields`, which counts offline shields as 0. `DamageTakenMultiplier` on the target's core multiplies all incoming damage (the Exposed debuff), and `ShieldDamageTaken` and `HullDamageTaken` the share each pool takes (resistances). All three are hit stats, resolved per hit (see "Conditions" below). A resistance is its own factor in `ResourceStat.Consume`, so a full resistance absorbs the hit instead of skipping that pool.
- **Reflection:** `HullDamageReflection` and `ShieldDamageReflection` on a core deal that percent of each hit's hull and shield damage back to its attacker, as a typeless hit that isn't reflected again.
- **Lifesteal:** `Lifesteal` on a core (a hit stat, resolved per hit dealt) repairs that percent of the damage each of its ship's hits takes (shields and hull) as hull. `ApplyDamage` hands it to the attacker's core (`Leech`); reflected damage doesn't count. Upgrades pick the hits with a hit condition: a `ShipCore` source tag for rams and clinches.
- **Hit payload:** a shot carries a `HitPayload` (`Assets/Scripts/Damage`), fixed when it's fired: damage, shield and hull multipliers, backstab, knockback, damage bonuses, source definition, attacker ship, and weapon. Nothing in it changes while the shot flies. Weapons build it with `WeaponModule.CreatePayload()`; projectiles store it with their fire point, and an explosion gets the payload, fire point, and on-hit effects from whatever exploded (missile, mine). A module that releases blasts of its own (`ExplosionAbility`, a ship module's `Explode` response) owns an `ExplosionStats`: prefab, diameter, damage, percent max hull, damage types, knockback. They live on the module, so upgrades reach them by tag, and `ExplosionStats.Release` builds the payload.
- **Hit:** one hit on one target: the payload plus what's specific to this target. `FiredFrom` (distance bonus), `From` (backstab when it's within the payload's `BackstabAngle` of straight above the target, 90° by default; the shield ripple), `Push` (knockback; its length scales the push), `EnemiesHitBefore` (multi-hit bonus), the on-hit effects, and `DamageScale` (a share of the whole damage, bonuses included). Projectiles and explosions keep their own hit counters. Tesla hits each ship from the previous link of its chain, and each jump reaches `ChainJumpRange` of the one before and deals `ChainJumpDamage` of its damage. Its evolutions are subclasses that override `PickTarget` and `Strike`, and chain targets beyond the first repeat their strike instead of jumping, each weaker by `ChainJumpDamage` (`TeslaModule.RepeatStrikes`): `ThunderSpearModule` locks onto the most-shielded enemy and adds bolts on it, and `ShockFieldModule` adds blasts around the ship sized to the weapon's range, only the first one applying on-hit effects. `BallLightningModule` overrides `Operate` instead: it never aims and fires a `BallLightningOrb` straight ahead, which strikes the ships around it (up to Chain Targets within Range × Chain Jump Range) and crawls while any is within reach. The orb carries everything it strikes with from launch (payload, on-hit effects, the target layers, and the bolts' look, `TeslaModule.BoltLook`), so it keeps going after its weapon is gone (user); its hits report to the weapon only while it's there. Its look has one size, the sprite's scale: the orb grows it to the reach plus the material's `_Margin` after launch, and the shader takes the reach from it. Each orb sets its own `_Seed` on its renderer, so orbs don't flicker in step. With `DischargeDamage` (the Discharge Legendary), an enemy any Tesla kills releases bolts to the closest enemies around it (`TeslaModule.OnHitLanded`, which every Tesla hit reports to), and their deaths discharge again.
- **Damage bonuses:** `ApplyDamage` gets the damage from `payload.Bonuses.Apply(hit, target)`. Weapons build a `DamageBonuses` from their bonus stats (percent max hull, percent of current shields, per unit of distance, per enemy hit before, execute, against debuffed targets, focus fire) into the payload. Momentum (fire rate after kills) lives on the weapon. New bonuses go into `DamageBonuses.Apply` and a weapon stat, so upgrades use them without code.
  - Percent max hull and percent of current shields are added to the hit's damage, and the other bonuses multiply the sum.
  - Distance counts from where the shot was fired to the target.
  - Multi-hit counts the enemies the shot hit before this one: pierced, caught earlier in the blast, or earlier in the Tesla chain.
  - Focus fire and momentum need the weapon's own history. Each hitter reports what its hit took back to the weapon (`HitPayload.ReportHit` → `WeaponModule.OnHitLanded`, skipped once the weapon is gone), which tracks the target it last hit, its hits in a row, and momentum after kills. The payload snapshots the focus target and stacks when fired, and the bonus applies only against that target.
  - The stats start at 0, so upgrades raise them with Flat values (Flat 20 = +20%).
  - A target is debuffed while it carries any on-hit effect. On-hit effects therefore need a finite duration (the default is infinite), and a one-shot effect ends itself in `Update`, like `MultiplyRigidbodyVelocityEffect`.
- **Shield recharge:** after `ShieldRegenDelay` without damage, shields refill at max ÷ `ShieldRechargeTime` × `ShieldRechargeSpeed` per second. The flat `ShieldRegen` is an always-on trickle. `ShieldRegenPercent` and `HPRegenPercent` add a percent of max per second next to the flat trickle and `HPRegen`. Any hit that takes shields or hull restarts the delay.
- **Knockback:** `Ship.ApplyKnockback` adds knockback × `Hit.Push` length, scaled by the target core's `KnockbackTaken` (from `KnockbackResistance`), to the ship's `KnockbackVelocity` along the push, up to `knockbackSpeedCap` (8). That part of the velocity is the pushes'; the rest is the ship's own, and thrusters steer, limit, and burst only their own part (`MovementModule.OwnVelocity`), so they never cancel a push and steering never stops. `Ship.FixedUpdate` fades the knockback part at the body's damping rate, as the physics fades the body, and a collision removes the part of it that runs into a wall or ship (`StopKnockbackAgainst`). Every ship has base drag (`MovementModule`'s `Drag` stat, 2), so pushes fade on their own, and thrust values include what it takes to fly against it. Numbers in `Docs/Balance.md` → "Knockback".
- **Purple shields:** `HardenedShields` on the core. While shields are up, `ShipCoreModule.BlocksControl` makes `Ship.TakeHit` skip the on-hit effects and knockback. The core recolours its own shield material, and the shield bars follow: the player's HUD bar in the dark fill colour (`HardenedShieldColor`), an enemy's thin bar in a brighter violet (`HardenedBarColor`) so it stays visible.
- **Shield visuals:** `ShipShield.shader` uses premultiplied blending: its colour is added light, and `_Cover` = 1 (purple shields) lets the fill also cover the hull. Each hit starts a ripple in one of 4 slots (`MaxRipples`, which must match `MAX_RIPPLES` in the shader). The overlay is drawn only while a hit flash lasts, because the shader is too costly to run on every ship.
- **Damage events:** `ShipCoreModule.OnDamageTaken` per ship and the static `OnAnyDamageTaken` for every ship carry a `DamageTaken`: its `Source` (the module definition the damage came from), the attacker ship, shields and hull taken, shields broken, and `Killed`. `TakeHit` returns the same value to whoever hit.

### Stats, effects, and upgrades

This pipeline spans most of the code:

1. An `UpgradeDefinition` holds a list of `Effect`s. Whenever the stack count changes, `UpgradeManager` passes copies made with `Effect.Copy(stacks)` to `EffectManager.SetEffects`, with the upgrade as the owner.
2. `EffectManager` owns the active effects, ticks their durations, and sets `shouldRecalculate` when the list changes. The recalculation runs once in its `Update`, not immediately.
3. Each module clears its modifiers, applies every effect where `IsApplicableTo(moduleDefinition)` is true (matched by `TagDefinition`), recalculates every stat listed in its `CollectStats`, then calls `OnStatsChanged`.

A `StatModifierEffect` can also grow with the player's level: its `perLevel` modifier is added once per level, and `GameController` marks the player's effects for recalculation on every level-up.

Stats (`ResourceStat`, `ScalarStat`, `BoolStat` in `Assets/Scripts/Modules/Stats.cs`) resolve to `(base + Flat) * (1 + Percent/100)`. Stacks of one upgrade add up (+25% × 4 = +100%), and percents from different sources multiply (×2 and ×2 give ×4), so -100% always wins. A percent below -100% counts as -100%. `BoolStat` is true if `Flat > 0`, false if `Flat < 0`, otherwise its base value.

**Conditions.** A `StatModifierEffect` can carry a `Condition` (`Assets/Scripts/Conditions`):
- A `HitCondition` (`SourceTagsCondition`; `FiredWithinCondition`, hits fired from within a range of the ship) can only be checked when a hit lands. `ModuleBase` keeps such modifiers aside, and only a `HitStat` uses them, through `Against(hit, owner)`; on any other stat they log a warning. The owner is the ship whose stat is resolved: the target for a resistance, the attacker for lifesteal. Damage over time, hazard zones, and Discharge are "fired" from the target's own position, so they always count as close.
- A `ShipCondition` (shields up or down, hull below a share, ability active, killed recently, kill streak, damaged, under fire, clinching) counts its modifier only while it holds. `EffectManager` asks every applied effect each frame (`Effect.ConditionChanged`) and recalculates when one flips.
- Conditions store nothing. Event conditions (`EventCondition`) read what the ship records: its kills (`KillCount`, `KillsWithin`) and the hits it takes by part (`HitCount`, `LastHitTime`, and `HitsWithin` for any part). Kill and hit times are kept for 30 s. `ClinchingCondition` reads `Ship.IsClinching` (in contact with a ship it rammed). Every ship condition also works as a ship-module trigger (see "Ship modules").

To add a stat:
- Append to `StatType`. Its values are serialized as integers, so never renumber them.
- Pass the type to the stat's constructor.
- Add the stat to the module's `CollectStats` override. A stat missing from it silently ignores effects.

On-hit effects arrive in a `Hit`; `Ship.TakeHit` gives each target its own copy and uses `EffectManager.AddHitEffect`:
- A repeat (a copy of the same asset effect at the same strength) only extends the one the ship has, which keeps running: a DOT keeps its ticks.
- Effects in the same slot (`SharesSlotWith`) don't stack. The strongest applies, the first of equals, and the others wait with their time running and take over when it ends: a 2 s slow that lands with a 0.5 s stun slows for the 1.5 s after it. Waiting effects reach neither modules nor the appearance, and a waiting DOT doesn't tick.
- A debuff's look is its own effect (`VisualEffect`, see "Appearance"), listed next to its gameplay effects with the same duration. Looks never wait in a slot, so a waiting debuff's look still shows.

Modules hand out effects through `ModuleBase.EmitEffects`, which scales their durations by the module's `Duration` modifier.

**Buff effects.** A `BuffEffectsEffect` adds effects to the buff of the modules it targets: an ability's, during it or after it (`TimedEffectAbility.afterEffects`), or a ship module's `ApplyEffects`. `ModuleBase` collects them on every recalculation, and `EmitBuffEffects` hands them out with the module's own. Stacks scale their strength. Ability upgrades use them to add a buff without scaling the ability's drawbacks.

**On-hit effects from upgrades.** A `HitEffectsEffect` gives the modules it targets extra on-hit effects (slow, stun, jam, expose), with a chance per hit. Stacks multiply the chance (up to 1); they multiply the nested effects' strength only with `stacksRaiseStrength`, so a debuff keeps the strength it's sized for, and their durations only with `stacksRaiseDuration` (stuns, which are always at full strength). `ModuleBase` rebuilds the granted ones on every recalculation, like modifiers. `EmitHitEffects` hands a shot its `HitEffects`: the module's own on-hit effects plus the granted sets with their chances, fixed when fired. `Ship.TakeHit` rolls them for each hit, so every ship a shot pierces or a blast catches, and every blast of a mine, rolls on its own. Every weapon's own on-hit list lives in `WeaponModule` (`GetHitEffects`); the core (ramming) and `ExplosionAbility` use the same helper.

**Damage over time.** `DamageOverTimeEffect` deals a percent of the target's max hull per second, in 0.5 s ticks, as typeless hits (1× to shields and hull) through `Ship.TakeHit`. One slot per ship: the strongest ticks, the others wait. `DamageTicks` counts the ticks for it and for hazard zones, the tick on the last moment included (4 s ticks 8 times). Effects that deal damage learn who handed them out from `Effect.OnEmittedBy`, which `ModuleBase.EmitEffects` calls on every copy, so `[Stats]` credits the weapon. A `HazardZone` (an explosive shot's `hazardPrefab`, left over its blast) hits every enemy inside the same way each tick for a few seconds; `HitPayload.PercentOfMaxHull` builds both payloads.

To add an `Effect`, override only the hooks it needs; they all default to doing nothing. Effects are handed out only as copies made with `Effect.Copy(times)`. Its default clones the effect, so override the protected `Stacked` only when strength scales with stacks or a multiplier, and `IsAtLeastAsStrongAs` with it. Definition assets are shared, so effects must not be mutated at runtime.

**Effect sources.** A ship's effects come in two ways: effects an owner holds, and effects attackers put on it (`AddHitEffect`, above). `AddEffect` and `RemoveEffect` are private. Anything that gives a ship effects for as long as it holds them (an upgrade, an ability while active, a ship-module feature, the spawner's enemy scaling, F4) calls `EffectManager.SetEffects(source, copies)` with itself as the owner, and `ClearEffects(source)` to end them. `HasEffects(source)` tells whether any are still running. `SetEffects` makes the owner's effects exactly the given copies:
- A copy equal to one the source already has restarts that one without reapplying it. Equal means made from the same asset effect (`Effect.Template`), with the same strength and duration.
- A changed copy replaces the old one.
- The source's copies missing from the list are removed.

So setting them again refreshes a timed buff instead of stacking it. Make copies with `Effect.Copy`, which records the template; `EmitEffects` already does.

**Appearance.** Gameplay effects carry no looks (user, block E). Effects that change how a ship looks or collides contribute through `Effect.ApplyToAppearance`; they don't change renderers or layers in `ApplyToShip`. `ShipAppearance` is rebuilt from all active effects on every recalculation, like stats:
- A look is a `VisualEffect`: it shows one `StatusVisual` prefab (a stun's sparks, a slow's smoke, a buff's thruster colour) and does nothing else. A debuff or buff lists it next to its gameplay effects, with the same duration. `ShipAppearance` keeps one instance per distinct prefab, oldest first, as a child of the ship; effects with the same prefab share it, and one no effect shows any more fades out.
- The prefab's `StatusVisual` draws its material over the hull, over each weapon, or both (`Placement`). Other components on it act while it's there: `ThrusterCut` stops the thrusters, `ShockSparks` flickers shocks on the hull, `HullTint` tints the hull and weapons, and a `ThrusterStyle` restyles the engine fire. A new look is a new prefab, no code, and each colour is its own prefab, since a look is identified by its prefab. Every stun, Thunder's EMP included, uses the same `StunVisual`.
- Tints multiply together and fade with their looks: a `HullTint` counts until its instance has faded out.
- Thruster styles (`ThrusterColor`, `ThrusterSmoke`) can't combine, so the newest look with one wins. `ShipAppearance` switches by emitting from fresh copies of the original thrusters, each styled by `ThrusterStyle.Apply`; the old copies stop emitting and their particles fade as they were. Nothing is saved and restored. `ShipAppearance.Thrusters` lists the particles that can emit, for looks that act on all of them (`ThrusterCut`).
- The ship is on the Ghost layer while any effect asks for it (`GhostEffect`, which is gameplay). The layer collides with nothing. `Ship.IsTargetable` (not a ghost, and not `Untargetable` on its core, a stat for staying solid but unpicked, as in Reaper's ambush) keeps weapons and enemy pilots from picking it: `RangeDetector.Targets` leaves such ships out, and weapons holding a target drop one that stops being targetable. Tesla's hits don't collide, so without that check a cloaked enemy kept being struck and pushed. Ghost looks are a see-through tint with faint dark smoke drifting through it (`StatusGhost`, `GhostSmokeMaterial`); Reaper's untargetable second after its Ghost is a lighter tint without smoke (`UntargetableVisual`). `Ship.ScaleVelocity` scales a ship's velocity with its knockback part (a stun's sudden stop): set a ship's velocity only through it or in its thrusters.

Overlapping effects therefore never leave a stale colour, style, or layer.

### Upgrade slots and evolution

The rules and numbers are in `Docs/Balance.md` → "Module structure". In gameplay a module is a weapon, a ship module, or the core. The core is everything the base ship comes with, including its thruster and ability.

**Binding.** Every upgrade is bound to one module definition (`boundModule`). It's offered only while that module is installed and fills that module's slots. Its effects may target any tags.
- Each player ship has its own core definition (`Assets/Resources/Modules/<Ship>Core`), whose `baseDefinition` is the shared `ShipCore.asset`. Enemies use the shared core directly.
- Bind a ship-specific upgrade to that ship's core, and an upgrade for every ship to the shared core. `ModuleManager.FindInstalled` matches a definition or one built on it, so `UpgradeManager.GroupOf` maps both to the ship's own core.
- Never bind to a thruster or ability definition: they have no slots of their own.

**Slots and roles.** `UpgradeManager` keeps 3 base slots per module, in pick order, plus the chosen evolution path. `CanTake` is the only rule for what drafts may offer. `UpgradeRole`:
- Base fills one of the 3 slots.
- Evolution fills the 4th slot, and only for its `evolutionPath` once the module evolved along it.
- Infinite takes no slot, ignores `maxStacks`, and appears only after evolution.

Owned upgrades can always stack up to `maxStacks`. `mutuallyExclusiveWith` blocks an upgrade while any listed one is owned, in either direction.

**Evolution.** A module is ready once its 3 slots hold max-stack upgrades and its definition lists `evolutionPaths`. `UpgradeDraftService` then mixes evolution options into upgrade drafts (`UpgradeDraftOption` is an upgrade or a module plus a path). Picking one calls `UpgradeManager.Evolve`:
- it records the path, which opens the 4th slot and the infinite upgrade;
- it calls `ModuleManager.ReplaceModule`, which swaps every instance of the module (including Yamato's copy) for the path's `evolvedPrefab` in the same parent;
- `OnModuleReplaced` lets the HUD weapon button and `DuplicateWeaponAbility` follow the swap.

An evolved prefab keeps the module's definition, so tags and upgrades carry over. Core evolution will swap the whole ship by rebuilding it from definitions and upgrade state. For now `Evolve` stubs it with an error, readiness skips the core, and cores have no paths.

**Validation.** `UpgradeValidation` (editor only) checks bindings, roles, paths, evolved prefabs, and ship cores. It runs from `HeatDeath/Validate Upgrades` and whenever drafts load in the editor.

### Data

Content is defined by ScriptableObjects (`Assets/Scripts/Data`, created under the `HeatDeath/` asset menu). How each type is found differs:

- **Ships, weapons, ship modules, upgrades:** loaded by `Resources.LoadAll` from `Assets/Resources/{Ships,Weapons,ShipModules,Upgrades}` in the draft services. Adding an asset there adds it to the game.
- **Evolution paths:** `Assets/Resources/EvolutionPaths`, listed on the module definition they evolve. Evolved prefabs are in `Assets/Prefabs/Modules/Weapons/Evolved`.
- **Sectors:** not loaded from `Resources`. They must be added to the `sectors` list on `EnemySpawnController` in the scene. Every sector needs 600 base scrap (within 2%), 8-10 waves, and a single wave holding an `isBoss` entry in its highest `waveOrder` group; `SectorDefinition` warns otherwise. Its totals don't refresh when a wave asset changes, so use its "Recalculate totals" context menu then.
- **Tags:** `Assets/Resources/ModuleTags`, referenced from module definitions and effects. A `StatModifierEffect` with no `targetTags` applies to nothing.

`Effect` lists use `[SerializeReference]` with `[SubclassSelector]` from the MackySoft package. Assets store the concrete class name, so renaming or moving an `Effect` subclass breaks them unless you add `[MovedFrom]`.

### Run flow

`GameController` (XP, levels), `EnemySpawnController` (sector and wave progression, then endless mode), and `GameUIController` are singletons, with `GameUIController` instantiated from the `GameUI` prefab by `GameController.Start`.

No player exists at scene start. The ship is picked in a draft, and `GameUIController` then calls `GameController.SpawnPlayer`, so code must not assume a player is present.

`GameController.OnLevelChanged` drives `GameUIController.StartDraftSequence`, which sets `Time.timeScale = 0` while drafts are shown. Levels in `weaponDraftLevels` (10, 30, 45) give a weapon draft, levels in `shipModuleDraftLevels` (5, 20, 35, 50) a ship-module draft, and other levels an upgrade draft. Pending drafts show in the order ship, weapon, ship module, upgrade. A weapon or ship-module draft with no candidates becomes an upgrade draft. Evolutions are options inside upgrade drafts, not a draft of their own. `Time.deltaTime`-based code therefore stops during drafts and pause.

A level costs `round(baseXPPerLevel + xpIncreasePerLevel × (level − 1))` scrap: 20, 21, 22, 24, and so on. `GameController.AddXP` multiplies all scrap by the player's ShipCore `XPGain` stat (base 1).

Enemy scaling follows run progress, not level or XP. `EnemySpawnController.StartWave` computes p = sectors started − 1 + wave index ÷ waves in the sector, once per wave. Each enemy spawned in that wave gets `enemyScalerEffects` stacked by M(p) − 1. They cover health, shields, shield regen, weapon damage, and ramming damage, and must have infinite duration. Shield recharge is a share of max shields, so it scales with shields; the shield-regen entry only scales the trickle. Its scrap reward is multiplied by `1 + xpRewardGrowthPerSector × p`. `Enemy.XPReward` and `WaveDefinition.TotalXP` stay base values. The formulas and keys are in `Docs/Balance.md`.

In a wave with an `isBoss` entry, the bosses spawn first, followed by the wave's `bossEscortAtStart` other enemies. The remaining enemies are held back and released in `bossEscortReleaseSteps` even groups as the bosses' health falls (not shields, which recharge), all of them by `releaseAllAtBossFraction`. The boss counts toward `maxConcurrentEnemies`, so leave room for a group. Dead bosses count as 0, so every escort spawns and the wave's scrap stays fixed.

`RunStatistics` (owned by `GameController`, in `Assets/Scripts/Statistics`) counts, for the whole run and the current wave: damage dealt per source (shields, hull, kills), damage the player took per attacker (enemy kind from `Ship.Kind`, the prefab's name, plus its source), the lowest hull, and ability uses (`AbilityModule.OnActivated`). It listens to `ShipCoreModule.OnAnyDamageTaken` and keeps the hit that killed the player. `EnemySpawnController` starts and ends its wave periods; every wave ends once with a `WaveResult` (cleared, skipped by F3 or a sector jump, died, quit). It's the base for run statistics: add counters to `StatisticsPeriod` and feed them from events.

**Run records.** `RunRecorder` (also owned by `GameController`) turns the statistics into a `RunRecord` and saves it once, when the run ends, as JSON (`JsonUtility`):
- Header: schema and game version, the git commit (editor only), platform, times, ship, outcome, killer, final level, and which dev shortcuts were used (`DevShortcuts` reports each F-key pressed).
- Per wave: sector, wave asset, run progress, enemy multiplier, level, duration, scrap, hull and shields, the statistics above, and its result.
- Every draft (kind, level, wave, every option offered, the pick) from `GameUIController`, and the final build (each weapon, ship module, and core with its path and upgrade stacks).
- Content is named by asset name, an evolution option as `module>path`. `JsonUtility` writes missing text as `""`. Raise `schemaVersion` when a field changes meaning.
- Every build saves records, since players' records may be collected for balancing later; only the `[Stats]` log is dev-only. The editor writes to `Runs/` in the project root (gitignored), builds to `Application.persistentDataPath/Runs`.
- A run is saved when the player dies (`GameController.OnRunEnded`, then the UI freezes the game until a tap reloads the scene), as "Died". Quitting (stopping play in the editor) saves nothing for now (user: quit runs cluttered `Runs/`); `Outcome.Quit` and `WaveResult.Quit` stay for when it does again. A run that never got a ship isn't saved. On phones, quitting isn't reliably detected.

The game area stays between 9:16 and 9:21 (width:height) on every platform, the editor included. `Pillarbox` (`Assets/Scripts/Visuals`) installs itself and adds black bars at the sides of a wider screen (tablets, desktop windows) or above and below a taller one:
- It sets `Camera.main.rect` to the area, and a camera behind it clears the bars while there are any.
- The UI's Panel Settings use the Expand match mode, which scales by the area's width (720 reference) in every case. `GameUIController` lays its root out inside the area with `Pillarbox.FitToArea`; a new UI document must do the same.
- Convert screen positions through the camera (`ScreenToWorldPoint`), and take the visible world size from `cam.aspect` and `orthographicSize`, not from `Screen.width`/`Screen.height`. The orthographic size fixes the visible height, so a taller screen shows a narrower slice of the world.

`ShipBounds` (on the scene's `Ship Bounds` object) keeps every ship in the play area: its four walls sit `overhang` (0.3) beyond the camera's sides and top, so ships can leave the view slightly, and at the bottom HUD's edge (`GameUIController.FreeArea`, measured from the HUD layout), so no ship hides under the buttons and bars; the top HUD is see-through and doesn't count. The walls follow the game area and the HUD. Steering targets stay inside them (`ControlBehaviour.ClampToPlayArea`). Enemies spawn above the screen, and the spawner lets each one in (`ShipBounds.LetIn`): it passes the walls and ignores knockback until its whole hull is inside, while it can already be hit and targeted.

**Enemy movement** (`Assets/Scripts/Modules/Controls`; the design is in `Docs/Design.md` → "Enemy behaviour"). Every enemy has an `EnemyPilotBehaviour` and a `CrowdBehaviour`. Each physics step the pilot builds a steering target in this order:
1. Its band (`minDistance`-`maxDistance` from the player, or the second band while `cycle` alternates) and `attitude`: evasive backs off to the band, steady holds its ground, lunge charges `lungeOvershoot` past the player on `lungeCooldown`, rammer flies at the player and skips the rest.
2. Its `side`: keeps its angle around the player, or stays within `aboveSpread` of straight above. `Top` skips the band and the rest of these steps: the ship holds a row `topDepth` below the highest spot it can reach and only follows the player sideways, plus wander and crowd (user: long-range ships whose weapons fire straight down shouldn't depend on distance).
3. The area search: if that spot isn't clear of the walls, a ship above the player first comes closer on the same line, down to `closestAbove`, so snipers keep their line of fire. Otherwise it turns along its band, the side it turned last first, and settles where the band meets the edge, so it slides instead of jumping or flipping sides.
4. Plus the wander (a random offset held for about `wanderInterval`, then a 0.6 s glide) and the crowd offset.
5. Kept clear of the walls by its hull radius plus a gap (`Ship.HullRadius`, from its solid colliders).

`CrowdBehaviour` keeps `spacing` between its hull and every ally's (allies are `EnemySpawnController.AliveEnemies`), and on top of that swarms (pulls toward allies within `radius`, only down to the spacing; `sameKindOnly` limits the pull) or spreads (pushes out to `radius`). Bosses have `strength` 0 and mass 10 (with ten times the thrust), so they hold their spot and allies steer around them. A burst thruster dashes whenever the target jumps far enough, so lunges and band changes become dashes without code of their own. The player's `FollowCursorBehaviour` is the other `ControlBehaviour`.

Desktop builds (Windows, macOS, Linux) are for testing the mobile game. Player Settings start them windowed at 540×960 with Resizable Window on, and Unity reopens the window at its last size. The window can take any shape; `Pillarbox` keeps the game area in range.

### Ship modules

Drafted modules for defense, mobility, and economy (`Assets/Scripts/Modules/Ship`). They aren't weapons, though a module may deal incidental damage. `ModuleManager.AddShipModule` instantiates a `ShipModuleDefinition`'s prefab on the ship root, with no mount and no HUD button.

A `ShipModule` does nothing by itself. It holds a list of `ShipModuleFeature`s picked in the inspector and forwards its lifecycle (`OnStart`, `Tick`, `OnDestroy`) and `CollectStats` to them, passing itself. It has no effect multiplier (user, block E). Each feature is its own effect source. The features:
- `PassiveEffects`: effects for as long as the module is installed.
- `Reaction`: a `ShipCondition` (see "Conditions"), a `ReactionMode`, a `Cooldown` stat, and `ReactionResponse`s.
  - `WhenStarts` reacts when the condition starts to hold (shields broken is `ShieldsDown` starting), `WhileHolds` whenever it holds, and `EachEvent` once per event an `EventCondition` counts, so each kill counts even when one blast kills several ships in a frame.
  - A reaction runs only while the cooldown is ready, and it restarts the cooldown. Once upgrades bring the cooldown below a buff's duration, the buff can stay up.
  - Responses: `ApplyEffects` is a timed buff; its effects need durations of their own, which the module's Duration modifier scales. When it ends, its after phase starts (`afterEffects`, plus what upgrades add with `BuffPart.After`: Phase Strike after Phase Shroud's ghost). `Explode` releases an `ExplosionStats` blast at the ship. `Repair` restores a percent of max hull and shields (`RepairHull`, `RepairShields`).

Upgrades for a ship module target its own tag: its stats (`Duration`, `Cooldown`, a response's repair or blast stats), and buff effects (`BuffEffectsEffect`) for its `ApplyEffects`.

New behaviour goes in as a new feature, condition, or response, not as a `ShipModule` subclass.

**Enemy abilities** use the same parts: a `ShipModule` on the enemy prefab's root, with a `ModuleDefinition` in `Assets/Resources/Data/EnemyModules` (drafts only load `Resources/ShipModules`, so players can't draft it). A timer is `AliveForCondition` with `ReactionMode.WhileHolds` and a cooldown: it first fires that long after the ship appears, then every cooldown. `ApplyEffects` can follow its buff with a second phase (`afterEffects`, with their own effect owner), as Harbringer's Overdrive turns into burnout. Blasts aimed at the player use `detectLayer` 8 (DetectPlayer). `AnchorVisual` (the Warden's anchor, the Dreadnought's broadside, the Pike's laser aim) cuts the engines and draws a `TargetingLine` straight ahead from the fire point (`WeaponModule.FirePoint`) of each weapon with its tags (Railgun, Laser), telegraphing the shot; `AimLineVisual` draws the same line without the engine cut, for a ship that keeps moving while it aims (Tempest). An aimed shot is built from parts: the weapon's own reload is too long to fire by itself (100 s; a reload starts full when the ship spawns), and the ability's after phase is an `InstantReloadEffect` that loads exactly one shot.

### Prefab conventions the code assumes

- Ship prefabs need a child named `TurretMounts`; `ModuleManager.AddWeapon` fills the first empty mount.
- A weapon prefab's first child is its fire point (`transform.GetChild(0)`).
- Ship-module prefabs hold only a `ShipModule` on the root, with its `moduleDefinition` set.
- Evolved prefabs have their module on the root with the base module's `moduleDefinition`. The base weapon's upgrades carry over, so an evolved value must survive them: build the evolved shape from stats the upgrades are meant to change (Octuple Shotgun is 8 `ProjectileDirections` of a normal shotgun volley, so Tight Pattern tightens every barrel), use a stat's `minValue` to protect a value, and avoid special values that a Flat upgrade would break or make useless (Particle Accelerator pierces 5, not −1: −1 means infinite, Piercing Rounds' +1 would make it 0, and an infinite pierce would leave the upgrade nothing to add). The Cannon's evolved versions show two ways to build one: a copy with new values (Minigun), or another module type with prefab variants for its projectile and explosion (Vacuum Cannon is a `MissileModule` whose shell doesn't steer).
- A player ship's `ShipCoreModule` sits on a child named `ShipCore`, with the ship's own core definition. `Ship` finds it with `GetComponentInChildren`.
- Player prefabs need an `AbilityModule` on the root, because `Player.Update` reads it without a null check. Space activates it.
- A ship's built-in traits (Thunder's electric damage, Reaper's backstab, Flash's fire rate) are effects in its prefab's `EffectManager` list, active from the start.
- Sorting layers, back to front: Background, Ships, Default, Turrets, Shields, Projectiles, Effects. Engine particles are on Effects, above guns and shields (user); the Harbringer and the Skiff keep theirs behind the hull.
- `WeaponModule` sets its own layer from the owning ship: `DetectEnemy` on the player's weapons, `DetectPlayer` on enemies'. `RangeDetector` targeting depends on these layers.
- Gameplay code doesn't run in edit mode (no `[ExecuteAlways]`). A selected weapon draws its range in the scene view as a gizmo (`WeaponModule.OnDrawGizmosSelected`).
- Input must work without a keyboard or mouse: phones have neither. Read the pointer through `Pointer.current` (mouse or touch), and null-check `Keyboard.current` and `Mouse.current` for desktop-only shortcuts.
- Projectiles get direction and speed separately (`Projectile.Initialize(direction, speed, module)`), so a projectile with speed 0, like the laser beam, still points along its shot.
- A shader that reads sizes from `unity_ObjectToWorld` (`LaserBeam`, `EMPWave`, `LightningRing`, `ToxicCloud`, `NaniteSwarm`, `VacuumPull`, `GrapplePulse`, `BallLightning` (also the Coil's Arc Bolt, through `ArcBoltMaterial`), the `Status*` shaders) needs the `"DisableBatching"="True"` tag: batching merges sprites into one world-space mesh with an identity matrix, which made Yamato's two laser beams invisible.

Keep each `.meta` file with its asset when moving or renaming, since prefabs and assets reference each other by the GUID stored there.
