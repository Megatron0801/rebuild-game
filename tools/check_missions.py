"""Checks the mission plan: numbering, variety, buildings, pacing. Writes nothing.

    python tools/check_missions.py
"""
import collections
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
PROJECTS = {"project"}


def load():
    region, missions = None, []
    for line in (ROOT / "Content" / "missions.psv").read_text(encoding="utf-8").splitlines():
        if not line or line.startswith("#"):
            continue
        if line.startswith("@"):
            region = line[1:]
            continue
        parts = line.split("|")
        if len(parts) != 8 or not all(parts):
            sys.exit(f"Bad line: {line}")
        keys = ("no", "type", "building", "minutes", "title", "task", "decision", "new")
        missions.append(dict(zip(keys, parts), region=region, no=int(parts[0]), minutes=float(parts[3])))
    return missions


def main():
    missions, errors = load(), []
    if [m["no"] for m in missions] != list(range(1, len(missions) + 1)):
        errors.append("numbering has a gap")
    for a, b in zip(missions, missions[1:]):
        if a["type"] == b["type"] and a["type"] not in PROJECTS and a["no"] > 2:
            errors.append(f"{a['no']} and {b['no']} have the same type {a['type']}")
    titles = collections.Counter(m["title"] for m in missions)
    errors += [f"title used twice: {t}" for t, n in titles.items() if n > 1]
    for region in dict.fromkeys(m["region"] for m in missions):
        own = [m for m in missions if m["region"] == region]
        types = collections.Counter(m["type"] for m in own)
        print(f"{region}: {len(own)} missions, {sum(m['minutes'] for m in own):.0f} min, {len({m['building'] for m in own})} places, {dict(types)}")
        if len(types) < 7:
            errors.append(f"{region} has only {len(types)} mission types")
        if own[-1]["type"] != "project":
            errors.append(f"{region} does not end with a project")
    print(f"total: {len(missions)} missions, {sum(m['minutes'] for m in missions) / 60:.1f} h on a first run")
    for error in errors:
        print("ERROR", error)
    sys.exit(bool(errors))


if __name__ == "__main__":
    main()
