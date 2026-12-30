"""Checks the packages of the React pages: fixed versions, licences that allow selling, and known weaknesses.

check_packages.py            what can be checked without the internet
check_packages.py --online   also asks for known weaknesses. No answer is only a note.
check_packages.py --release  the same, but no answer is a problem
"""

import json
import re
import subprocess
import sys
from pathlib import Path

WEB = Path(__file__).resolve().parent.parent / "src/Shared/App.Screens/Web"
# What is sold inside the program. These only ask that their text comes along.
SOLD = {"MIT", "ISC", "0BSD", "BSD-2-Clause", "BSD-3-Clause", "Apache-2.0"}
# Tools that build the pages and are not in the program.
TOOLS = SOLD | {"MPL-2.0", "BlueOak-1.0.0", "CC0-1.0", "Python-2.0"}


def find_problems(package, lock):
    """All that is wrong, as lines of text."""
    wanted = {**package.get("dependencies", {}), **package.get("devDependencies", {})}
    problems = [f"{name} has no fixed version: {version}" for name, version in wanted.items() if not re.fullmatch(r"\d+\.\d+\.\d+", version)]
    for path, entry in lock["packages"].items():
        if not path:
            continue
        name = path.rpartition("node_modules/")[2]
        if entry.get("license") not in (TOOLS if entry.get("dev") or entry.get("devOptional") else SOLD):
            problems.append(f"{name} has a licence that nobody checked: {entry.get('license')}")
        if not entry.get("integrity") or not entry.get("resolved", "").startswith("https://registry.npmjs.org/"):
            problems.append(f"{name} does not come from the usual place, or cannot be recognised.")
    return problems


def weaknesses(answer):
    """Reads what npm audit said. None means that it could not ask."""
    try:
        found = json.loads(answer)
    except ValueError:
        return None
    if "vulnerabilities" not in found:
        return None
    return [f"{name} has a known weakness ({entry['severity']})." for name, entry in found["vulnerabilities"].items() if entry["severity"] in ("high", "critical")]


def main(how):
    problems = find_problems(json.loads((WEB / "package.json").read_text()), json.loads((WEB / "package-lock.json").read_text()))
    if how in ("--online", "--release"):
        asked = subprocess.run(["npm", "audit", "--json"], cwd=WEB, capture_output=True, text=True, timeout=60)
        known = weaknesses(asked.stdout)
        if known is None and how == "--online":
            print("note: known weaknesses of the packages could not be asked for.")
        problems += ["Known weaknesses of the packages could not be asked for."] if known is None and how == "--release" else known or []
    print("\n".join(problems) or "ok: packages of the React pages")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else ""))
