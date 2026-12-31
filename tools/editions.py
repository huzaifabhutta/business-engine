"""The editions of the program. Each kind of business has one, in src/Businesses/KIND/Edition.props."""

import shlex
import sys
import xml.etree.ElementTree as tree
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SHIPPED = ROOT / "src/Businesses"
FOR_TESTS = ROOT / "tests/Kinds"


@dataclass(frozen=True)
class Edition:
    """One kind of business, with the names of its program."""

    kind: str
    product: str
    program: str
    port: int
    features: tuple
    folder: Path

    @property
    def ports(self):
        """For the business, the test database beside it, and the demonstration: each one open here, and encrypted for others (SharedAddress)."""
        return [p for first in (self.port, self.port + 1, self.port + 10) for p in (first, first + 363)]


def read(folder):
    """The edition in a folder."""
    entry = tree.parse(folder / "Edition.props").getroot().find("ItemGroup/BusinessKind")
    features = tuple(f for f in entry.get("Features").split(";") if f)
    return Edition(entry.get("Include"), entry.get("Product"), entry.get("Program"), int(entry.get("Port")), features, folder)


def read_all(*places):
    """All editions in these places, usually only those that customers can get."""
    return [read(file.parent) for place in places or (SHIPPED,) for file in sorted(place.glob("*/Edition.props"))]


def find(kind):
    """The edition of a kind, also of one for tests."""
    return next(e for e in read_all(SHIPPED, FOR_TESTS) if e.kind == kind)


def problems(editions):
    """What two of them would share on one computer, and what the build expects."""
    found = []
    for name in ("kind", "product", "program"):
        values = [getattr(e, name) for e in editions]
        found += [f"Two editions have the {name} {v}." for v in sorted({v for v in values if values.count(v) > 1})]
    taken = [p for e in editions for p in e.ports]
    found += [f"Two editions use port {p}." for p in sorted({p for p in taken if taken.count(p) > 1})]
    found += [f"{e.folder.name} is the folder of {e.kind}." for e in editions if e.folder.name != e.kind]
    found += [f"The program of {e.kind} must have a name of letters only." for e in editions if not (e.program.isascii() and e.program.isalpha())]
    found += [f"{e.kind} misses {part}.{e.kind}." for e in editions for part in ("Modules", "Screens", "Demo") if not (e.folder / f"{part}.{e.kind}/{part}.{e.kind}.csproj").is_file()]
    found += [f"{e.kind} needs Program.ico before a customer gets it." for e in editions if e.folder.parent == SHIPPED and not (e.folder / "Program.ico").is_file()]
    return found


def main(*args):
    """Lists the kinds, or writes what a shell script needs about one of them."""
    if not args:
        print("\n".join(e.kind for e in read_all()))
        return
    edition = find(args[0])
    icon = edition.folder / "Program.ico"
    for name, value in {"KIND": edition.kind, "PRODUCT": edition.product, "PROGRAM": edition.program, "PORT": edition.port, "PORTS": ",".join(map(str, edition.ports)), "ICON": icon if icon.is_file() else ""}.items():
        print(f"EDITION_{name}={shlex.quote(str(value))}")


if __name__ == "__main__":
    main(*sys.argv[1:])
