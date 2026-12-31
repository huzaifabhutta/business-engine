"""Checks that a finished program contains only its own kind of business: no library, page or word of another one."""

import re
import sys
from pathlib import Path

import editions

PARTS = ("Modules", "Screens", "Demo")


def own_words(folder):
    """The names of all words that a kind has, from its words.js."""
    file = next(iter(folder.glob("*/Pages/words.js")), None)
    return set(re.findall(r'^\s*"([^"]+)":\s*\[', file.read_text(), re.M)) if file else set()


def shared_words():
    """Words that belong to the program itself. A kind may say them in its own way."""
    pages = editions.ROOT / "src/Shared/App.Screens/Pages"
    return {name for file in pages.rglob("words.js") for name in re.findall(r'^\s*"([^"]+)":\s*\[', file.read_text(), re.M)}


def find_problems(folder, edition, every):
    """What does not belong into the program of an edition."""
    files = [p for p in folder.rglob("*") if p.is_file()]
    names = {p.name for p in files}
    features = {f for e in every for f in e.features} - set(edition.features)
    strangers = [e for e in every if e.kind != edition.kind]
    found = [f"Modules.{part}.dll is missing." for part in (edition.kind, *edition.features) if f"Modules.{part}.dll" not in names]
    found += [f"{part}.{e.kind}.dll belongs to another edition." for e in strangers for part in PARTS if f"{part}.{e.kind}.dll" in names]
    found += [f"Modules.{f}.dll is a part that this edition does not have." for f in sorted(features) if f"Modules.{f}.dll" in names]

    # Pages and words are inside of libraries, under these names.
    known = shared_words() | own_words(edition.folder)
    marks = {f"a page of {e.kind}": [f"Pages/react/{e.kind.lower()}/", f"businesses/{e.kind.lower()}/"] for e in strangers}
    marks |= {f"words of {e.kind}": [f'"{word}":' for word in sorted(own_words(e.folder) - known)] for e in strangers}
    ours = [p for p in files if re.match(r"(App|Modules|Screens|Demo|Engine|Connectors)\.", p.name) or p.stem == edition.program]
    for file in ours:
        data = file.read_bytes()
        found += [f"{file.name} contains {what}." for what, texts in marks.items() if any(t.encode() in data or t.encode("utf-16-le") in data for t in texts)]
    return found


def main(folder, kind):
    """Prints what is wrong."""
    found = find_problems(Path(folder), editions.find(kind), editions.read_all(editions.SHIPPED, editions.FOR_TESTS))
    print("\n".join(found) or f"ok: nothing of another edition is in {Path(folder).parent.name} for {kind}")
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
