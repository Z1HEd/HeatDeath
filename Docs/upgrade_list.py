#!/usr/bin/env python3
"""Write Docs/Upgrades.md: every upgrade, grouped by the module it's bound to, with its effects.

Reads the assets directly, so rerun it after changing upgrades:
    python3 Docs/upgrade_list.py
"""
import re
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
RESOURCES = ROOT / "Assets" / "Resources"
OUTPUT = ROOT / "Docs" / "Upgrades.md"

RARITIES = ["Common", "Rare", "Epic", "Legendary"]
ROLES = ["Base", "Evolution", "Infinite", "Evolved"]
# Effect.stacking (StackScaling) values other than the default, Strength.
STACKING = {1: "stacks raise duration", 2: "stacks raise strength and duration", 3: "not scaled by stacks"}
# TriggerEffect.mode (TriggerMode): when it fires.
TRIGGER_MODES = ["when its condition starts", "while its condition holds", "on each event",
                 "on lethal damage (left at 1 hull)", "on a hit about to land (blocks it: no damage, effects, or push)",
                 "on a kill, before its scrap is paid"]
# ShipRank, for KilledRankCondition.
SHIP_RANKS = ["normal enemy", "miniboss", "boss"]
# ModuleEventCondition.kind (ModuleEvent): what the module counts.
MODULE_EVENTS = ["event", "shot", "kill", "hit"]
# What an event condition counts, for a trigger on each event (TriggerMode.EachEvent).
CONDITION_EVENTS = {"ShieldsDownCondition": "each time the ship's shields break",
                    "ShieldsUpCondition": "each time the ship's broken shields come back",
                    "AbilityActiveCondition": "on each use of the ability",
                    "KilledRecentlyCondition": "on each kill",
                    "RammedCondition": "on each ram",
                    "LevelGainedCondition": "on each level the player gains"}
# DamagedCondition.part (DamagedPart): what the hit took.
DAMAGED_PARTS = ["shields or hull", "shields", "hull"]
GUID = re.compile(r"guid: ([0-9a-f]{32})")


# --- Reading Unity's YAML (only the subset the assets use) ---

def read_asset(path):
    """The asset's MonoBehaviour fields as nested dicts and lists; leaf values stay strings."""
    lines = []
    for raw in path.read_text(encoding="utf-8").splitlines():
        if not raw.strip() or raw.startswith(("%", "---")):
            continue
        text = raw.lstrip(" ")
        indent = len(raw) - len(text)
        if lines and wraps_onto(lines[-1], indent):
            lines[-1] = (lines[-1][0], lines[-1][1] + " " + text)
        else:
            lines.append((indent, text))
    value, _ = parse_block(lines, 1, lines[1][0])  # lines[0] is "MonoBehaviour:"
    return value


def wraps_onto(previous, indent):
    """Unity wraps long text onto deeper lines: a line deeper than a key that already has a value continues it."""
    prev_indent, text = previous
    if text.startswith("- "):
        prev_indent, text = prev_indent + 2, text[2:]
    _, colon, rest = text.partition(":")
    return indent > prev_indent and bool(colon) and bool(rest.strip())


def unquote(text):
    """Unity quotes text with special characters: 'it''s' is it's."""
    if len(text) >= 2 and text[0] == text[-1] == "'":
        return text[1:-1].replace("''", "'")
    if len(text) >= 2 and text[0] == text[-1] == '"':
        return text[1:-1]
    return text


def parse_block(lines, i, indent):
    if lines[i][1].startswith("- "):
        return parse_list(lines, i, indent)
    return parse_mapping(lines, i, indent)


def parse_mapping(lines, i, indent):
    result = {}
    while i < len(lines) and lines[i][0] == indent and not lines[i][1].startswith("- "):
        key, _, rest = lines[i][1].partition(":")
        rest = rest.strip()
        i += 1
        if rest == "[]":
            result[key] = []
        elif rest:
            result[key] = unquote(rest)
        elif i < len(lines) and (lines[i][0] > indent or
                                 (lines[i][0] == indent and lines[i][1].startswith("- "))):
            # Unity writes a list at its key's own indent, a mapping deeper.
            result[key], i = parse_block(lines, i, lines[i][0])
        else:
            result[key] = ""
    return result, i


def parse_list(lines, i, indent):
    result = []
    while i < len(lines) and lines[i][0] == indent and lines[i][1].startswith("- "):
        item = lines[i][1][2:]
        if item.startswith("{") or ":" not in item:
            result.append(item)
            i += 1
        else:
            # A mapping item: its first entry is on the dash line, the rest two spaces deeper.
            lines[i] = (indent + 2, item)
            value, i = parse_mapping(lines, i, indent + 2)
            result.append(value)
    return result, i


def guid_of(reference):
    match = GUID.search(reference or "")
    return match.group(1) if match else None


def number(text):
    value = float(text)
    return int(value) if value.is_integer() else round(value, 4)


# --- Names for the things assets reference ---

def build_guid_index():
    """GUID → asset path, for every asset under Assets."""
    index = {}
    for meta in (ROOT / "Assets").rglob("*.meta"):
        match = re.search(r"^guid: ([0-9a-f]{32})", meta.read_text(encoding="utf-8"), re.M)
        if match:
            index[match.group(1)] = meta.with_suffix("")
    return index


def load_stat_names():
    source = (ROOT / "Assets" / "Scripts" / "Modules" / "Stats" / "StatType.cs").read_text(encoding="utf-8")
    body = source.split("enum StatType", 1)[1].split("}", 1)[0]
    return {int(value): name for name, value in re.findall(r"(\w+)\s*=\s*(\d+)", body)}


class Names:
    def __init__(self):
        self.paths = build_guid_index()
        self.stats = load_stat_names()

    def asset(self, reference):
        path = self.paths.get(guid_of(reference))
        return path.stem if path else "?"

    def tags(self, references):
        return "[" + ", ".join(self.asset(r) for r in references or []) + "]"


# --- Describing effects ---

def describe_modifier(modifier, suffix=""):
    parts = []
    flat, percent = number(modifier.get("Flat", "0")), number(modifier.get("Percent", "0"))
    if flat:
        parts.append(f"{flat:+}{suffix}")
    if percent:
        parts.append(f"{percent:+}%{suffix}")
    return " ".join(parts)


def describe_condition(condition, names):
    kind, data = condition["type"], condition.get("data", {})
    if kind == "SourceTagsCondition":
        every = "every source but " if int(data.get("allBut", 0)) else ""
        return f"on hits from {every}" + names.tags(data.get("tags"))
    if kind == "TargetAloneCondition":
        return f"against a target with no ally within {number(data.get('radius', '3')):g} units"
    if kind == "TargetShieldsDownCondition":
        return "against a target whose shields are down (it has shields, none up)"
    if kind == "FiredWithinCondition":
        return f"on hits fired within {number(data['range'])}"
    if kind == "FiredBeyondCondition":
        return f"on hits fired from {number(data['range'])}+ away"
    if kind == "HullBelowCondition":
        return f"while hull below {number(data['share']) * 100:g}%"
    if kind == "ShieldsBelowCondition":
        return f"while shields below {number(data['share']) * 100:g}%"
    if kind == "ShieldsFullCondition":
        return "while shields are full"
    if kind == "RepairingCondition":
        return f"while the module's steady repair {'stands still' if int(data.get('inverted', 0)) else 'is at work'}"
    if kind == "AbilityRechargingCondition":
        return "while the ability recharges"
    if kind == "KilledRecentlyCondition":
        return f"for {number(data['seconds'])} s after a kill"
    if kind == "KilledRankCondition":
        return f"for {number(data.get('seconds', '4')):g} s after a {SHIP_RANKS[int(data.get('rank', 2))]} kill"
    if kind == "AttackerWithinCondition":
        return f"on hits that land within {number(data.get('range', '4')):g} units of the attacker"
    if kind in ("KillStreakCondition", "UnderFireCondition"):
        what = "kills" if kind == "KillStreakCondition" else "hits taken"
        return f"at {data.get('count', '5')} {what} within {number(data.get('seconds', '4')):g} s"
    if kind == "BurstedWithinCondition":
        return f"for {number(data['seconds'])} s after a burst"
    if kind == "RammedCondition":
        return f"for {number(data.get('seconds', '0.25')):g} s after a ram"
    if kind == "LingeringDamageCondition":
        return "from damage over time and hazard zones"
    if kind == "ModuleEventCondition":
        event = MODULE_EVENTS[int(data.get("kind", 0))]
        return f"for {number(data.get('seconds', '0.25')):g} s after each {names.asset(data.get('module'))} {event}"
    # Hit conditions that count an amount: the modifier counts once per unit of it.
    if kind == "FiredDistanceCondition":
        return "per unit the shot flew to the target, bounces included"
    if kind == "EnemiesHitBeforeCondition":
        return f"per enemy the shot hit before (up to {data.get('maxCounted', '5')})"
    if kind == "TargetHullMissingCondition":
        return "times the share of hull the target is missing"
    if kind == "TargetShieldsLeftCondition":
        return "times the share of its max shields the target has up"
    if kind == "FiredSlowlyCondition":
        return "times how slowly the ship flew when it fired (in full up to a third of its speed)"
    if kind == "FiredFastCondition":
        return "times how fast the ship flew when it fired (in full at full speed)"
    if kind == "EnemiesNearAttackerCondition":
        return (f"per enemy within {number(data.get('radius', '5')):g} units of the ship when it fires "
                f"(up to {data.get('maxCounted', '4')})")
    if kind == "EnemiesNearTargetCondition":
        return (f"per enemy within {number(data.get('radius', '5')):g} units of the ship that's hit "
                f"(up to {data.get('maxCounted', '4')})")
    if kind == "DebuffKindsCondition":
        beyond = "" if int(data.get("countFirst", 0)) else " beyond the first"
        return f"per kind of debuff on the target{beyond} (up to {data.get('maxCounted', '2')})"
    if kind == "TargetMaxHullCondition":
        return "per 100 max hull of the target (a percent of it)"
    if kind == "TargetShieldsCondition":
        return "per 100 active shields of the target (a percent of them)"
    if kind == "AttackerMaxHullCondition":
        return "per 100 max hull of the attacker (a percent of it)"
    if kind == "AttackerHullMissingCondition":
        return "times the share of hull the attacker is missing"
    if kind == "OversizedHitCondition":
        pool = "shields" if int(data.get("ofShields", 0)) else "hull"
        return f"on the part of a hit above {number(data.get('share', '0.25')) * 100:g}% of the ship's max {pool}"
    if kind == "AttackerShieldsCondition":
        return "per 100 active shields of the attacker as it fires (a percent of them)"
    if kind == "AttackerRammingCondition":
        return "per 100 ramming damage of the attacker (a percent of it)"
    if kind == "AttackerBlockedDamageCondition":
        return "per 100 damage the attacker blocked since it last became invincible (a percent of it)"
    if kind == "OriginMaxShieldsCondition":
        return "per 100 max shields of the ship a blast went off at (a percent of them; none on shots)"
    if kind == "OriginMaxHullCondition":
        return "per 100 max hull of the ship a blast went off at (a percent of it; none on shots)"
    if kind == "TargetDestroyedCondition":
        return "if the hit destroyed its target"
    if kind == "TargetAboveCondition":
        return f"against targets above {number(data.get('share', '0.5')) * 100:g}% of their hull and shields"
    if kind == "TargetDebuffedCondition":
        return "against debuffed targets"
    if kind == "FromBehindCondition":
        return "on hits from behind (backstab)"
    if kind == "RangeFalloffCondition":
        within = number(data.get("fullWithin", "0.4")) * 100
        end = number(data.get("atRangeEnd", "-0.5"))
        return f"in full within {within:g}% of the weapon's range, falling to {end:g} times that at its end and beyond"
    if kind == "DamagedCondition":
        part = DAMAGED_PARTS[int(data.get("part", 0))]
        return f"for {number(data.get('seconds', '0.25')):g} s after the ship takes a hit to {part}"
    if kind == "GiverNotPhasedCondition":
        return "once the ship that put it there is no longer phased out"
    fields = ", ".join(f"{k} {v}" for k, v in data.items() if not isinstance(v, (dict, list)))
    name = re.sub(r"Condition$", "", kind)
    return f"while {name}" + (f" ({fields})" if fields else "")


def describe_effect(rid, refs, names):
    entry = refs.get(rid)
    if entry is None:
        return "?"
    kind, data = entry["type"], entry.get("data", {})
    duration = data.get("duration", {}).get("baseValue", "Infinity")
    timed = "" if duration == "Infinity" else f"for {number(duration)} s"
    # What stacks raise, when it isn't the default (strength): Effect.stacking. And whether the module's Duration
    # upgrades leave it as it is: Effect.fixedDuration.
    notes = [STACKING.get(int(data.get("stacking", 0))), "fixed length" if int(data.get("fixedDuration", 0)) else None]
    notes = ", ".join(note for note in notes if note)
    if notes:
        timed = f"{timed} ({notes})".strip()
    # The modules the effect reaches come first: "[Cannon] Damage +9%".
    tags = names.tags(data["targetTags"]) if data.get("targetTags") else ""

    def nested(key):
        return "; ".join(describe_effect(r["rid"], refs, names) for r in data.get(key, []))

    def join(*parts):
        return " ".join(part for part in parts if part)

    # A stackable effect counts its strength once per stack, and each repeat adds one (a mark, a trigger firing again).
    # Its stacks go all at once, or one by one.
    fading = ", fading one at a time" if int(data.get("stacksFadeOneByOne", 0)) else ""
    per_stack = (f"per stack (each repeat adds one, up to {data.get('maxStacks', '5')}{fading}),"
                 if int(data.get("isStackable", 0)) else "")

    if kind == "StatusEffect":
        # What the kind does is in the "Effect kinds" table; a strength of 1 goes without saying.
        strength = number(data.get("strength", "1"))
        return join(f"**{names.asset(data.get('kind'))}**", f"{strength:g}" if strength != 1 else "", per_stack, timed)
    if kind == "StatModifierEffect":
        stat = names.stats.get(int(data["stat"]), f"stat {data['stat']}")
        condition = refs.get(data.get("condition", {}).get("rid"))
        # StatModifierEffect.trueDamage: added after every multiplier, so nothing changes it.
        true_damage = "as true damage" if int(data.get("trueDamage", 0)) else ""
        return join(tags, stat, describe_modifier(data.get("statModifier", {})), per_stack,
                    describe_modifier(data.get("perLevel", {}), " per level"),
                    describe_condition(condition, names) if condition else "", true_damage, timed)
    if kind == "BuffEffectsEffect":
        return join(tags, f"buff: {nested('effects')}")
    if kind == "DelayedEffect":
        when = "when the buff ends" if duration == "Infinity" else f"after {timed.removeprefix('for ')}"
        return f"{when}: {nested('effects')}"
    if kind == "HitEffectsEffect":
        condition = refs.get(data.get("condition", {}).get("rid"))
        extra = f", {describe_condition(condition, names)}" if condition else ""
        chance = number(data["chance"]) * 100
        return join(tags, f"on hit, {chance:g}% chance{extra}: {nested('effects')}")
    if kind == "VisualEffect":
        return join("look", names.asset(data.get("prefab")), timed)
    if kind == "MultiplyRigidbodyVelocityEffect":
        return f"velocity ×{number(data['multiplier'])}"
    if kind == "TriggerEffect":
        condition = refs.get(data.get("condition", {}).get("rid"))
        mode = int(data.get("mode", 0))
        when = TRIGGER_MODES[mode]
        if condition and mode == 2 and condition["type"] == "ModuleEventCondition":
            event = MODULE_EVENTS[int(condition.get("data", {}).get("kind", 0))]
            when = f"on each {names.asset(condition['data'].get('module'))} {event}"
        elif condition and mode == 2 and condition["type"] == "DamagedCondition":
            when = f"on each hit to the ship's {DAMAGED_PARTS[int(condition.get('data', {}).get('part', 0))]}"
        elif condition and mode == 2 and condition["type"] in CONDITION_EVENTS:
            when = CONDITION_EVENTS[condition["type"]]
        elif condition and mode == 1 and condition["type"] == "AliveForCondition":
            # A plain timer: from the start, or that long after the ship appears.
            seconds = number(condition.get("data", {}).get("seconds", "5"))
            when = f"from {seconds:g} s after the ship appears" if seconds else "all the time"
        elif condition:
            when = f"{when}, {describe_condition(condition, names)}"
        cooldown = number(data.get('cooldown', '10'))
        # Fixed: Cooldown modifiers of its module don't reach it (TriggerEffect.fixedCooldown).
        fixed = " (fixed)" if int(data.get("fixedCooldown", 0)) else ""
        every = f", every {cooldown:g} s{fixed}" if cooldown > 0 else ""
        interruption = refs.get(data.get("interruptedBy", {}).get("rid"))
        return join(f"trigger {when}{every}:", nested("effects"),
                    f"(held {timed})" if timed else "",
                    f"(ended {describe_condition(interruption, names)})" if interruption else "",
                    "(purple shields don't block it)" if int(data.get("alwaysLands", 0)) else "")
    if kind == "RammedShipEffect":
        return f"hands the ship it rammed: {nested('effects')}"
    if kind == "RecoverDamageEffect":
        parts = [f"{number(data.get(f'{part}Percent', '0')):g}% of the damage {verb}"
                 for part, verb in (("hull", "the hull takes"), ("shield", "the shields take"))
                 if number(data.get(f"{part}Percent", "0"))]
        return f"gives back {' and '.join(parts)}, over {number(data.get('seconds', '5')):g} s after each hit"
    if kind == "StoredRepairEffect":
        return (f"while the module's steady repair has nothing left to do, stores a repair of "
                f"{number(data.get('perSecond', '1')):g}% of max hull per second, up to "
                f"{number(data.get('maxStored', '10')):g}% (stacks raise this); used all at once below "
                f"{number(data.get('usedBelow', '0.5')) * 100:g}% hull")
    if kind == "TargetPriorityEffect":
        # TargetPriority classes: the first decides, the next breaks its ties; Retarget switches to a better target.
        def priority(r):
            entry = refs.get(r["rid"], {})
            text = re.sub(r"(?<!^)(?=[A-Z])", " ", entry.get("type", "?")).lower()
            return text + (" (switching to a better one)" if int(entry.get("data", {}).get("retarget", 0)) else "")
        return join(tags, "targets first by", ", then ".join(priority(r) for r in data.get("priorities", [])))
    if kind == "ProjectileRouteEffect":
        # FlankingProjectileRoute: "flanking route".
        route = refs.get(data.get("route", {}).get("rid"), {}).get("type", "?").replace("Projectile", "")
        return join(tags, "homing shots take a", re.sub(r"(?<!^)(?=[A-Z])", " ", route).lower())
    if kind == "SpreadOnDeathEffect":
        return (f"enemies that die with **{names.asset(data.get('kind'))}** pass it, all stacks and its whole duration, "
                f"to enemies within {number(data.get('reach', '2')):g} units")
    if kind == "RepairEffect":
        hull, shields = number(data.get("hull", "0")), number(data.get("shields", "0"))
        # On an enemy it hits, it repairs the ship that handed it out (Chain Repairs).
        whose = "your ship for" if int(data.get("repairsGiver", 0)) else ""
        # RepairEffect.damageWithin: shares of what was just lost instead of the max (Rewind).
        within = number(data.get("damageWithin", "0"))
        if within:
            return join("gives back", whose, f"{hull:g}% of the damage the hull and {shields:g}% of the damage the shields "
                        f"took in the last {within:g} s")
        return join("repairs", whose, f"{hull:g}% of max hull" if hull else "",
                    f"{shields:g}% of max shields" if shields else "")
    if kind == "RecoilEffect":
        return f"kicks the ship back at {number(data.get('speed', '6')):g} units per second"
    if kind == "ReflectDamageEffect":
        # Each hit's damage to the hull, to the shields, and the ship's own max hull per hit on the hull.
        parts = [f"{number(data.get(key, '0')):g}% of {what}"
                 for key, what in (("hullPercent", "the damage the hull takes"),
                                   ("shieldPercent", "the damage the shields take"),
                                   ("maxHullPercent", "the ship's max hull for each hit on the hull"))
                 if number(data.get(key, "0"))]
        return join("deals back", " and ".join(parts), "as true damage", timed)
    if kind == "ShieldsToHullEffect":
        return (f"max hull grows by {number(data.get('percent', '150')):g}% of max shields; shields stay empty, and what "
                f"recharges them repairs the hull")
    if kind == "RamThroughEffect":
        return "enemies its rams destroy don't slow the ship"
    if kind == "BreakShieldsEffect":
        return "breaks the ship's own shields, if any are up"
    if kind == "BlockedDebuffEffect":
        return f"each debuff the ship's purple shields block hands its attacker: {nested('effects')}"
    if kind == "BlockedHitLookEffect":
        return join("look where it blocks a hit:", names.asset(data.get("look")))
    if kind == "ActivateAbilityEffect":
        return "starts the ability, even while it recharges"
    if kind == "StartBuffEffect":
        return "starts the module's buff if its cooldown is ready"
    if kind == "ExtendBuffEffect":
        # ExtendBuffEffect.kind: the ship's effects of that kind instead of the module's buff.
        extended = guid_of(data.get("kind"))
        what = f"**{names.asset(data.get('kind'))}**" if extended else "the module's running buff (or ability)"
        return f"makes {what} last {number(data.get('seconds', '0.5')):g} s longer"
    if kind == "ChangeTriggerEffect":
        condition = refs.get(data.get("condition", {}).get("rid"))
        when = TRIGGER_MODES[int(data.get("mode", 0))]
        return join(tags, f"its own triggers fire {when} instead" +
                    (f", {describe_condition(condition, names)}" if condition else ""))
    if kind == "DelayDamageEffect":
        return f"damage to the ship waits {number(data.get('seconds', '5')):g} s, then takes hull only"
    if kind == "CutDelayedDamageEffect":
        return f"takes {number(data.get('percent', '25')):g}% off all damage still waiting to land"
    if kind == "InstantReloadEffect":
        percent = number(data.get("percent", "100"))
        return join("readies", tags, "at once") if percent >= 100 else join(f"takes {percent:g}% off the reload of", tags)
    if kind == "RarityWeightEffect":
        lowest, highest = int(data.get("lowest", 1)), int(data.get("highest", 3))
        rarities = RARITIES[lowest] if lowest == highest else f"{RARITIES[lowest]} to {RARITIES[highest]}"
        new = "new " if int(data.get("onlyNew", 0)) else ""
        percent = number(data.get("percent", "25"))
        return f"{new}{rarities} upgrades " + ("never appear" if percent <= -100 else f"{percent:+g}% likely") + " in drafts"
    if kind == "DraftEffect":
        extra, rerolls = (number(data.get(key, "0")) for key in ("extraOptions", "rerollsPerSector"))
        parts = [f"upgrade drafts offer {extra:g} more" if extra else "",
                 f"{rerolls:g} draft rerolls per sector" if rerolls else ""]
        return ", ".join(part for part in parts if part)
    if kind == "RaiseOptionEffect":
        return f"{number(data.get('chance', '20')):g}% chance per draft that a random option becomes the next rarity"
    if kind == "SaveDraftsEffect":
        return f"upgrade drafts wait for {data.get('waitFor', '5')}, then {data.get('thenGive', '6')} come at once"
    if kind == "PlatingEffect":
        return (f"every {data.get('killsPerPlate', '8')} kills build a plate that blocks a hit, up to "
                f"{data.get('maxPlates', '1')} (stacks raise this)")
    if kind == "ModuleEventEffect":
        return "counts an event for the module that handed it out"
    if kind == "DischargeEffect":
        return (f"each enemy the ship kills strikes the {data.get('targets', '2')} closest enemies within "
                f"{number(data.get('reach', '3')):g} units for {number(data.get('percentOfMaxShields', '25')):g}% of its "
                f"max shields (true damage); their deaths do the same")
    if kind == "SharedDamageEffect":
        return join(f"ships tethered to it take {number(data.get('percent', '20')):g}% of the damage it takes, as true "
                    f"damage", timed)
    if kind == "TetherEffect":
        return join(f"tethers the {data.get('count', '2')} nearest allies within {number(data.get('reach', '4')):g} units,"
                    f" pulled {number(data.get('pull', '1')):g} units in", timed)
    if kind == "DamageOverTimeEffect":
        # Its HitterStats' damage per second and damage types, and its own bonuses (built-in effects: a percent of max
        # hull per second).
        hitter = data.get("hitterStats", {})
        per_second, shields, hull = (number(hitter.get(key, {}).get("baseValue", "0"))
                                     for key in ("damage", "shieldDamage", "hullDamage"))
        bonuses = nested("builtInEffects")
        parts = [f"{per_second:g} damage per second (×{shields:g} to shields, ×{hull:g} to hull)" if per_second else "",
                 f"per second: {bonuses}" if bonuses else ""]
        return join(", ".join(p for p in parts if p), timed)
    if kind == "ChainJumpEffect":
        return join(f"when it ends ({timed.removeprefix('for ')}) or the ship dies:" if timed else "when the ship dies:",
                    f"jumps to the nearest ally within {number(data.get('reach', '3')):g} units and hands it the module's"
                    f" on-hit effects, up to {data.get('maxJumps', '2')} jumps, never the same ship twice")
    if kind == "ExplodeEffect":
        share = number(data.get("weaponShare", "0")) * 100
        if share:
            return f"blast with {share:g}% of the weapon's blast diameter and damage, without on-hit effects"
        hitter = data.get("hitterStats", {})

        def base(key):
            return number(hitter.get(key, {}).get("baseValue", "0"))
        hits = [f"{base('damage')} damage" if base("damage") else "", nested("builtInEffects"),
                f"knockback {base('knockback')}" if base("knockback") else ""]
        hits = ", ".join(hit for hit in hits if hit) or "no damage"
        # The module's on-hit effects come with it (ModuleBase.EmitHitEffects), next to its own, at a share of their
        # strength (Chain Field), or not at all (Arc Burst).
        granted = number(data.get("grantedShare", "1"))
        having = "without" if granted == 0 else "with" if granted == 1 else f"with {granted * 100:g}% of"
        extra = nested("hitEffects")
        return join(f"blast {number(data.get('diameter', '1')):g} across ({hits}), {having} the module's on-hit "
                    f"effects", f"and: {extra}" if extra else "")
    fields = ", ".join(f"{k} {v}" for k, v in data.items()
                       if k != "duration" and not isinstance(v, (dict, list)))
    return join(tags, kind + (f" ({fields})" if fields else ""), timed)


# --- Collecting upgrades ---

def describe_effects(asset, names):
    """The upgrade's own `effects` list."""
    refs = {r["rid"]: {"type": re.search(r"class: (\w*)", r["type"]).group(1), "data": r.get("data") or {}}
            for r in asset.get("references", {}).get("RefIds", []) if r.get("rid") != "-2"}
    return [describe_effect(e["rid"], refs, names) for e in asset.get("effects", []) or []]


def investment_text(reference, names):
    """What one Common pick grows (the Module bonus), as its card shows it: "+5% max hull"."""
    guid = guid_of(reference)
    if guid not in names.paths:
        return None
    asset = read_asset(names.paths[guid])
    return f"+{number(asset.get('percentPerPick', '0'))}% {asset.get('cardText', '')}"


def load_upgrades(names):
    upgrades = []
    for path in sorted((RESOURCES / "Upgrades").rglob("*.asset")):
        asset = read_asset(path)
        effects = describe_effects(asset, names)
        excludes = [names.asset(r) for r in asset.get("mutuallyExclusiveWith", [])]
        banned = [names.asset(r).removesuffix("Core") for r in asset.get("bannedShips", [])]
        bonus = investment_text(asset.get("investment"), names)
        upgrades.append({
            "name": asset.get("displayName") or path.stem,
            "guid": guid_of(path.with_name(path.name + ".meta").read_text(encoding="utf-8")),
            "evolved_guid": guid_of(asset.get("evolvedForm")),
            "path": path.relative_to(ROOT).as_posix(),
            "description": asset.get("description", ""),
            "module": guid_of(asset.get("boundModule")),
            "role": int(asset.get("role", 0)),
            "path_guid": guid_of(asset.get("evolutionPath")),
            "rarity": int(asset.get("rarity", 0)),
            "stacks": int(asset.get("maxStacks", 1)),
            "effects": effects + ([f"excludes {', '.join(excludes)}"] if excludes else [])
                       + ([f"never offered on {', '.join(banned)}"] if banned else [])
                       + ([f"Module bonus per Common pick: {bonus} (instead of the module's)"] if bonus else []),
        })
    # Name each evolved form after the base upgrade that evolves into it.
    for upgrade in upgrades:
        evolved = next((u for u in upgrades if upgrade["evolved_guid"] and u["guid"] == upgrade["evolved_guid"]), None)
        if evolved:
            evolved["from"] = upgrade["name"]
    return upgrades


def load_modules(folder):
    """(guid, definition, title) for every module definition in a Resources folder, in name order."""
    modules = []
    for path in sorted((RESOURCES / folder).glob("*.asset")):
        guid = guid_of(path.with_name(path.name + ".meta").read_text(encoding="utf-8"))
        definition = read_asset(path)
        modules.append((guid, definition, definition.get("displayName") or path.stem))
    return modules


def load_cores():
    """The shared core first ("every ship"), then each ship's core built on it."""
    modules = load_modules("Modules")
    shared = next(m for m in modules if m[1].get("m_Name") == "ShipCore")
    ships = [(guid, definition, definition["m_Name"].removesuffix("Core"))
             for guid, definition, _ in modules if guid_of(definition.get("baseDefinition")) == shared[0]]
    return [(shared[0], shared[1], "Every ship (shared core)")] + ships


# --- Writing the page ---

def cell(text):
    return text.replace("|", "\\|").replace("\n", " ")


def kinds_section(names):
    """What each kind of on-hit effect does (EffectKind)."""
    rows = ["## Effect kinds", "",
            "What an on-hit effect of each kind does at strength 1 (Slow 50 is 50 times that: -50%). A ship has at most "
            "one of each: a stronger one replaces it, an equal one starts its time again, a weaker one does nothing.", "",
            "| Kind | Does | Immune afterwards | Counts as a debuff |", "|---|---|---|---|"]
    for path in sorted((RESOURCES / "EffectKinds").glob("*.asset")):
        kind = read_asset(path)
        immunity = number(kind.get("immunity", "0"))
        rows.append(f"| {path.stem} | {cell('; '.join(describe_effects(kind, names)))} | "
                    f"{f'{immunity:g} s' if immunity else 'no'} | {'yes' if int(kind.get('isDebuff', 1)) else 'no'} |")
    return rows + [""]


def table(upgrades):
    rows = ["| Upgrade | Rarity | Stacks | Description | Effects |", "|---|---|---|---|---|"]
    for u in sorted(upgrades, key=lambda u: (u["rarity"], u["name"])):
        stacks = "∞" if u["role"] == 2 else str(u["stacks"])
        link = f"[{u['name']}](../{u['path']})" + (f" (from {u['from']})" if u.get("from") else "")
        rows.append(f"| {link} | {RARITIES[u['rarity']]} | {stacks} | {cell(u['description'])} | "
                    f"{cell('; '.join(u['effects']))} |")
    return rows


def module_section(guid, definition, title, upgrades, names):
    own = [u for u in upgrades if u["module"] == guid]
    lines = [f"### {title}", ""]
    bonus = investment_text(definition.get("investment"), names)
    if bonus:
        lines += [f"Module bonus per Common pick: {bonus}.", ""]
    base = [u for u in own if u["role"] == 0]
    if base:
        lines += ["**Base**", ""] + table(base) + [""]
    evolved = [u for u in own if u["role"] == 3]
    if evolved:
        lines += ["**Evolved forms** (replace their base upgrade when the module evolves)", ""] + table(evolved) + [""]
    for reference in definition.get("evolutionPaths", []) or []:
        path_guid = guid_of(reference)
        path = read_asset(names.paths[path_guid]) if path_guid in names.paths else {}
        # The evolved version: a weapon's or ship module's replacement, or a core's whole player ship.
        prefab = names.paths.get(guid_of(path.get("evolvedPrefab")))
        version = f" ([{prefab.stem}](../{prefab.relative_to(ROOT).as_posix()}))" if prefab else ""
        lines += [f"**Evolution: {path.get('displayName', '?')}**{version}: {path.get('description', '')}", ""]
        evolution = [u for u in own if u["role"] == 1 and u["path_guid"] == path_guid]
        lines += (table(evolution) if evolution else ["No evolution upgrades yet."]) + [""]
    infinite = [u for u in own if u["role"] == 2]
    if infinite:
        lines += ["**Infinite**", ""] + table(infinite) + [""]
    if not own:
        lines += ["No upgrades yet.", ""]
    return lines, own


def summary_row(name, own):
    base = [sum(1 for u in own if u["role"] == 0 and u["rarity"] == r) for r in range(4)]
    evolution = sum(1 for u in own if u["role"] == 1)
    infinite = sum(1 for u in own if u["role"] == 2)
    evolved = sum(1 for u in own if u["role"] == 3)
    return f"| {name} | {' / '.join(map(str, base))} | {evolved} | {evolution} | {infinite} | {len(own)} |"


def main():
    names = Names()
    upgrades = load_upgrades(names)
    groups = [("Weapons", load_modules("Weapons")),
              ("Ship modules", load_modules("ShipModules")),
              ("Cores", load_cores())]

    body, summary, listed = [], [], set()
    for heading, modules in groups:
        body += [f"## {heading}", ""]
        for guid, definition, title in modules:
            lines, own = module_section(guid, definition, title, upgrades, names)
            body += lines
            summary.append(summary_row(title, own))
            listed.update(u["path"] for u in own)

    unbound = [u for u in upgrades if u["path"] not in listed]
    if unbound:
        body += ["## Not bound to a listed module", ""] + table(unbound) + [""]
    body += kinds_section(names)

    header = [
        "# Upgrades",
        "",
        "Generated by `python3 Docs/upgrade_list.py` from the upgrade assets; don't edit it by hand, rerun the "
        "script after changing upgrades. Effects use the code's stat names (`StatType`), tags are in [brackets], "
        "a flat value adds to the stat's base and a percent multiplies it (`Docs/Balance.md`). Effects are per "
        "stack: stacks multiply an effect's strength (an on-hit set's chance) unless it says otherwise in "
        "parentheses (`CLAUDE.md`). A \"fixed length\" effect keeps its duration when the module's Duration "
        "upgrades lengthen the rest (`Effect.fixedDuration`). What an on-hit effect in **bold** does is under "
        "\"Effect kinds\" at the end. Each module has 3 base slots. Every pick also grows the module's Module bonus "
        "(its investment, listed per module; an upgrade that grows another one says so): a Common pick by the "
        "listed amount, a Rare by ×1.4, an Epic ×2, a Legendary ×4 (its evolved twist ×6), an infinite upgrade "
        "×1; evolving grows none. Picks into the same bonus add up (`Docs/Balance.md`). Infinite upgrades unlock "
        "once the evolution slot holds a max-stack upgrade. \"Per level\" effects stop growing at level 100 "
        "(`GameController.levelScalingCap`).",
        "",
        f"{len(upgrades)} upgrades. Base counts are Common / Rare / Epic / Legendary.",
        "",
        "| Module | Base | Evolved | Evolution | Infinite | Total |",
        "|---|---|---|---|---|---|",
    ]
    OUTPUT.write_text("\n".join(header + summary + [""] + body), encoding="utf-8")
    print(f"Wrote {OUTPUT.relative_to(ROOT)}: {len(upgrades)} upgrades, {len(unbound)} unbound.")


if __name__ == "__main__":
    main()
