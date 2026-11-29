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
ROLES = ["Base", "Evolution", "Infinite"]
BUFF_PARTS = ["during", "after"]
GUID = re.compile(r"guid: ([0-9a-f]{32})")


# --- Reading Unity's YAML (only the subset the assets use) ---

def read_asset(path):
    """The asset's MonoBehaviour fields as nested dicts and lists; leaf values stay strings."""
    lines = []
    for raw in path.read_text(encoding="utf-8").splitlines():
        if not raw.strip() or raw.startswith(("%", "---")):
            continue
        text = raw.lstrip(" ")
        lines.append((len(raw) - len(text), text))
    value, _ = parse_block(lines, 1, lines[1][0])  # lines[0] is "MonoBehaviour:"
    return value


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
            result[key] = rest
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
    source = (ROOT / "Assets" / "Scripts" / "Modules" / "Stats.cs").read_text(encoding="utf-8")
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
        return "on hits from " + names.tags(data.get("tags"))
    if kind == "FiredWithinCondition":
        return f"on hits fired within {number(data['range'])}"
    if kind == "HullBelowCondition":
        return f"while hull below {number(data['share']) * 100:g}%"
    if kind == "KilledRecentlyCondition":
        return f"for {number(data['seconds'])} s after a kill"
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
    # The modules the effect reaches come first: "[Cannon] Damage +9%".
    tags = names.tags(data["targetTags"]) if data.get("targetTags") else ""

    def nested(key):
        return "; ".join(describe_effect(r["rid"], refs, names) for r in data.get(key, []))

    def join(*parts):
        return " ".join(part for part in parts if part)

    if kind == "StatModifierEffect":
        stat = names.stats.get(int(data["stat"]), f"stat {data['stat']}")
        condition = refs.get(data.get("condition", {}).get("rid"))
        return join(tags, stat, describe_modifier(data.get("statModifier", {})),
                    describe_modifier(data.get("perLevel", {}), " per level"),
                    describe_condition(condition, names) if condition else "", timed)
    if kind == "BuffEffectsEffect":
        return join(tags, f"buff ({BUFF_PARTS[int(data.get('part', 0))]}): {nested('effects')}")
    if kind == "HitEffectsEffect":
        flags = [label for key, label in (("stacksRaiseStrength", "stacks raise strength"),
                                          ("stacksRaiseDuration", "stacks raise duration"))
                 if data.get(key) == "1"]
        extra = f" ({', '.join(flags)})" if flags else ""
        chance = number(data["chance"]) * 100
        return join(tags, f"on hit, {chance:g}% chance{extra}: {nested('effects')}")
    if kind == "VisualEffect":
        return join("look", names.asset(data.get("prefab")), timed)
    if kind == "MultiplyRigidbodyVelocityEffect":
        return f"velocity ×{number(data['multiplier'])}"
    fields = ", ".join(f"{k} {v}" for k, v in data.items()
                       if k != "duration" and not isinstance(v, (dict, list)))
    return join(tags, kind + (f" ({fields})" if fields else ""), timed)


# --- Collecting upgrades ---

def load_upgrades(names):
    upgrades = []
    for path in sorted((RESOURCES / "Upgrades").rglob("*.asset")):
        asset = read_asset(path)
        refs = {r["rid"]: {"type": re.search(r"class: (\w*)", r["type"]).group(1), "data": r.get("data") or {}}
                for r in asset.get("references", {}).get("RefIds", []) if r.get("rid") != "-2"}
        effects = [describe_effect(e["rid"], refs, names) for e in asset.get("effects", [])]
        excludes = [names.asset(r) for r in asset.get("mutuallyExclusiveWith", [])]
        upgrades.append({
            "name": asset.get("displayName") or path.stem,
            "path": path.relative_to(ROOT).as_posix(),
            "description": asset.get("description", ""),
            "module": guid_of(asset.get("boundModule")),
            "role": int(asset.get("role", 0)),
            "path_guid": guid_of(asset.get("evolutionPath")),
            "rarity": int(asset.get("rarity", 0)),
            "stacks": int(asset.get("maxStacks", 1)),
            "effects": effects + ([f"excludes {', '.join(excludes)}"] if excludes else []),
        })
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


def table(upgrades):
    rows = ["| Upgrade | Rarity | Stacks | Description | Effects |", "|---|---|---|---|---|"]
    for u in sorted(upgrades, key=lambda u: (u["rarity"], u["name"])):
        stacks = "∞" if u["role"] == 2 else str(u["stacks"])
        link = f"[{u['name']}](../{u['path']})"
        rows.append(f"| {link} | {RARITIES[u['rarity']]} | {stacks} | {cell(u['description'])} | "
                    f"{cell('; '.join(u['effects']))} |")
    return rows


def module_section(guid, definition, title, upgrades, names):
    own = [u for u in upgrades if u["module"] == guid]
    lines = [f"### {title}", ""]
    base = [u for u in own if u["role"] == 0]
    if base:
        lines += ["**Base**", ""] + table(base) + [""]
    for reference in definition.get("evolutionPaths", []) or []:
        path_guid = guid_of(reference)
        path = read_asset(names.paths[path_guid]) if path_guid in names.paths else {}
        lines += [f"**Evolution: {path.get('displayName', '?')}**: {path.get('description', '')}", ""]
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
    return f"| {name} | {' / '.join(map(str, base))} | {evolution} | {infinite} | {len(own)} |"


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

    header = [
        "# Upgrades",
        "",
        "Generated by `python3 Docs/upgrade_list.py` from the upgrade assets; don't edit it by hand, rerun the "
        "script after changing upgrades. Effects use the code's stat names (`StatType`), tags are in [brackets], "
        "a flat value adds to the stat's base and a percent multiplies it (`Docs/Balance.md`). Effects are per "
        "stack; on-hit effects stack their chance (`CLAUDE.md`). Each module has 3 base slots.",
        "",
        f"{len(upgrades)} upgrades. Base counts are Common / Rare / Epic / Legendary.",
        "",
        "| Module | Base | Evolution | Infinite | Total |",
        "|---|---|---|---|---|",
    ]
    OUTPUT.write_text("\n".join(header + summary + [""] + body), encoding="utf-8")
    print(f"Wrote {OUTPUT.relative_to(ROOT)}: {len(upgrades)} upgrades, {len(unbound)} unbound.")


if __name__ == "__main__":
    main()
