#!/usr/bin/env python3
"""Stamps a build (release spec 3.1, P8-RL-1): writes src/Ravensguard.Game/build_info.json with the version, the git commit and the date.

    python3 tools/release/stamp.py [--version 1.0.0] [--commit abc1234] [--date 2026-12-01] [--out PATH] [--check]

The version defaults to the VERSION file at the repository root, the commit to `git rev-parse --short=7 HEAD` and the date to today (UTC, or SOURCE_DATE_EPOCH when set, so the same
commit stamps the same bytes). A tag build passes the tag as the version: `v1.0.0` stamps 1.0.0. Prints the version. --check only prints what would be written.
The game reads the file as res://build_info.json (Diagnostics/BuildStamp.cs); a run without it is the development version.
"""
import argparse, datetime, json, os, re, subprocess, sys

root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--version")
ap.add_argument("--commit")
ap.add_argument("--date")
ap.add_argument("--out", default=os.path.join(root, "src", "Ravensguard.Game", "build_info.json"))
ap.add_argument("--check", action="store_true")
a = ap.parse_args()

version = a.version
if not version:
    with open(os.path.join(root, "VERSION"), encoding="utf-8") as f:
        version = f.read().strip()
version = version[1:] if version.startswith("v") else version
if not re.fullmatch(r"\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?", version):
    sys.exit(f"stamp: '{version}' is not a version (1.0.0 or 1.0.0-rc.1)")

commit = a.commit
if not commit:
    try:
        commit = subprocess.check_output(["git", "-C", root, "rev-parse", "--short=7", "HEAD"], text=True, stderr=subprocess.DEVNULL).strip()
    except Exception:
        commit = ""
if commit and not re.fullmatch(r"[0-9a-f]{7,40}", commit):
    sys.exit(f"stamp: '{commit}' is not a commit")

date = a.date
if not date:
    epoch = os.environ.get("SOURCE_DATE_EPOCH")
    d = datetime.datetime.fromtimestamp(int(epoch), datetime.timezone.utc) if epoch else datetime.datetime.now(datetime.timezone.utc)
    date = d.strftime("%Y-%m-%d")

text = json.dumps({"version": version, "commit": commit, "date": date}, indent=2) + "\n"
if a.check:
    sys.stdout.write(text)
else:
    with open(a.out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
print(version)
