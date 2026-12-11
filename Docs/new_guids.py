#!/usr/bin/env python3
"""Prints fresh GUIDs for new assets' .meta files, one per line, none already used under Assets/.

Usage: python3 Docs/new_guids.py [count]   (default 1)
"""
import re
import sys
import uuid
from pathlib import Path

ASSETS = Path(__file__).resolve().parent.parent / "Assets"


def used_guids():
    found = set()
    for meta in ASSETS.rglob("*.meta"):
        match = re.search(r"^guid: ([0-9a-f]{32})", meta.read_text(errors="ignore"), re.M)
        if match:
            found.add(match.group(1))
    return found


def main():
    count = int(sys.argv[1]) if len(sys.argv) > 1 else 1
    used = used_guids()
    for _ in range(count):
        guid = uuid.uuid4().hex
        while guid in used:
            guid = uuid.uuid4().hex
        used.add(guid)
        print(guid)


if __name__ == "__main__":
    main()
