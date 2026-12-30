#!/usr/bin/env python3
"""Summarises saved run records (written by RunRecorder) for balancing.

Usage: python3 Docs/run_report.py [folder] [--all] [--commit PREFIX] [--ship NAME]

The folder defaults to Runs/ in the project root. Runs that used dev shortcuts are left out unless --all,
and records of another schema version always are. Standard library only.

Records name content by asset name; an evolution draft option is "module>path". JsonUtility writes missing
text as "", so "" means none. Damage per source comes from cleared waves only, whose durations are complete.
"""
import argparse
import json
import math
import os
import sys
from collections import defaultdict

SCHEMA_VERSION = 1


def load_runs(args):
    runs, left_out = [], defaultdict(int)
    for name in sorted(os.listdir(args.folder)):
        if not name.endswith(".json"):
            continue
        try:
            with open(os.path.join(args.folder, name), encoding="utf-8") as file:
                run = json.load(file)
        except (OSError, ValueError) as error:
            print(f"Can't read {name}: {error}", file=sys.stderr)
            continue

        if run.get("schemaVersion") != SCHEMA_VERSION:
            left_out["other schema version"] += 1
        elif run["devShortcuts"] and not args.all:
            left_out["used dev shortcuts"] += 1
        elif args.commit and not (run["commit"] or "").startswith(args.commit):
            left_out["other commit"] += 1
        elif args.ship and run["ship"] != args.ship:
            left_out["other ship"] += 1
        else:
            runs.append(run)
    return runs, left_out


def evolutions(run):
    """Each evolved module's path and the wave it evolved in."""
    evolved = {}
    for draft in run["drafts"]:
        if draft["kind"] == "Upgrade" and ">" in draft["picked"]:
            module, path = draft["picked"].split(">")
            evolved[module] = (path, draft["wave"])
    return evolved


def source_label(source, wave, evolved):
    """A module counts as evolved from the wave it evolved in, so that wave mixes both forms."""
    if source in evolved and wave >= evolved[source][1]:
        return f"{source}>{evolved[source][0]}"
    return source


def progress_bucket(progress):
    """Run progress in half-sector steps: 0.0 is the first half of sector 1, 1.5 the second half of sector 2."""
    return math.floor(progress * 2) / 2


def table(title, headers, rows):
    print(f"\n{title}")
    if not rows:
        print("  (nothing yet)")
        return
    cells = [headers] + [[str(cell) for cell in row] for row in rows]
    widths = [max(len(row[i]) for row in cells) for i in range(len(headers))]
    for row in cells:
        print("  " + "  ".join(cell.ljust(width) for cell, width in zip(row, widths)))


def report_runs(runs):
    by_ship = defaultdict(list)
    for run in runs:
        by_ship[run["ship"]].append(run)
    rows = []
    for ship, ship_runs in sorted(by_ship.items()):
        levels = [run["finalLevel"] for run in ship_runs]
        cleared = [sum(wave["result"] == "Cleared" for wave in run["waves"]) for run in ship_runs]
        deaths = sum(run["outcome"] == "Died" for run in ship_runs)
        rows.append([ship, len(ship_runs), deaths, f"{sum(levels) / len(levels):.1f}", max(levels),
                     f"{sum(cleared) / len(cleared):.1f}"])
    table("Runs by ship", ["ship", "runs", "died", "avg level", "best level", "avg waves cleared"], rows)


def report_deaths(runs):
    where, killers = defaultdict(int), defaultdict(int)
    for run in runs:
        if run["outcome"] != "Died":
            continue
        if run["waves"]:
            last = run["waves"][-1]
            where[(last["sector"], last["index"] + 1, last["wave"])] += 1
        killers[(run["killedBy"] or "?", run["killedBySource"] or "?")] += 1
    table("Where runs died", ["sector", "wave", "wave asset", "deaths"],
          [[*key, count] for key, count in sorted(where.items())])
    table("What killed the player", ["enemy", "source", "kills"],
          [[*key, count] for key, count in sorted(killers.items(), key=lambda item: -item[1])])


def report_damage_dealt(runs):
    # (bucket, source) -> [waves, dps sum, dps / enemy multiplier sum, kills]
    totals = defaultdict(lambda: [0, 0.0, 0.0, 0])
    for run in runs:
        evolved = evolutions(run)
        for wave in run["waves"]:
            if wave["result"] != "Cleared" or wave["duration"] <= 0:
                continue
            for dealt in wave["dealt"]:
                dps = (dealt["shields"] + dealt["hull"]) / wave["duration"]
                entry = totals[(progress_bucket(wave["progress"]),
                                source_label(dealt["source"], wave["number"], evolved))]
                entry[0] += 1
                entry[1] += dps
                entry[2] += dps / wave["enemyMultiplier"]
                entry[3] += dealt["kills"]
    rows = [[f"{bucket:.1f}", source, waves, f"{dps / waves:.1f}", f"{scaled / waves:.1f}", f"{kills / waves:.1f}"]
            for (bucket, source), (waves, dps, scaled, kills) in sorted(totals.items())]
    table("Damage dealt per source, by run progress (cleared waves)",
          ["progress", "source", "waves", "avg DPS", "DPS / enemy mult", "kills / wave"], rows)


def report_damage_taken(runs):
    # (enemy, source) -> [shields, hull, hits, damage / enemy multiplier]
    totals = defaultdict(lambda: [0.0, 0.0, 0, 0.0])
    for run in runs:
        for wave in run["waves"]:
            for taken in wave["taken"]:
                entry = totals[(taken["enemy"] or "?", taken["source"] or "?")]
                entry[0] += taken["shields"]
                entry[1] += taken["hull"]
                entry[2] += taken["hits"]
                entry[3] += (taken["shields"] + taken["hull"]) / wave["enemyMultiplier"]
    rows = [[enemy, source, f"{shields:.0f}", f"{hull:.0f}", hits, f"{scaled / hits:.1f}"]
            for (enemy, source), (shields, hull, hits, scaled)
            in sorted(totals.items(), key=lambda item: -(item[1][0] + item[1][1]))]
    table("Damage taken per attacker (all waves)",
          ["enemy", "source", "shields", "hull", "hits", "per hit / enemy mult"], rows)


def report_picks(runs):
    # (kind, option) -> [offered, picked]
    counts = defaultdict(lambda: [0, 0])
    for run in runs:
        for draft in run["drafts"]:
            # Rerolled: nothing was picked, and the next record is the draft that replaced it.
            if draft["picked"] == "Reroll":
                continue
            for option in draft["offered"]:
                counts[(draft["kind"], option)][0] += 1
            counts[(draft["kind"], draft["picked"])][1] += 1
    rows = [[kind, option, offered, picked, f"{100 * picked / offered:.0f}%"]
            for (kind, option), (offered, picked)
            in sorted(counts.items(), key=lambda item: (item[0][0], -item[1][1] / item[1][0]))]
    table("Pick rates (picked / offered)", ["draft", "option", "offered", "picked", "rate"], rows)


def main():
    default_folder = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Runs")
    parser = argparse.ArgumentParser(description="Summarise HeatDeath run records.")
    parser.add_argument("folder", nargs="?", default=default_folder)
    parser.add_argument("--all", action="store_true", help="include runs that used dev shortcuts")
    parser.add_argument("--commit", help="only runs recorded at a commit starting with this")
    parser.add_argument("--ship", help="only runs with this ship (asset name)")
    args = parser.parse_args()

    runs, left_out = load_runs(args)
    print(f"{len(runs)} runs" + "".join(f", {count} left out ({why})" for why, count in left_out.items()))
    if not runs:
        return

    report_runs(runs)
    report_deaths(runs)
    report_damage_dealt(runs)
    report_damage_taken(runs)
    report_picks(runs)


if __name__ == "__main__":
    main()
