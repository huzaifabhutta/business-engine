"""Checks that the folder of the Windows app has everything for a computer without .NET, and all of it for the same kind of computer."""

import struct
import sys
from pathlib import Path

import editions

MACHINES = {"x64": 0x8664, "arm64": 0xAA64}
# The program, .NET, WPF, the web server, the database, and the drawing of receipts.
NATIVE = ["coreclr.dll", "hostfxr.dll", "hostpolicy.dll", "wpfgfx_cor3.dll", "PresentationNative_cor3.dll", "e_sqlite3.dll", "libSkiaSharp.dll", "libHarfBuzzSharp.dll"]
MANAGED = ["PresentationFramework.dll", "Microsoft.AspNetCore.dll", "App.Desk.dll", "App.Site.dll", "Connectors.Punjab.dll"]


def machine_of(file):
    """The kind of computer that a Windows program file is for."""
    data = file.read_bytes()
    if data[:2] != b"MZ":
        return None
    start = struct.unpack_from("<I", data, 0x3C)[0]
    return struct.unpack_from("<H", data, start + 4)[0] if data[start:start + 4] == b"PE\0\0" else None


def has_icon(program, icon):
    """Whether the largest picture of the icon is in the program. In a file with icons, 16 bytes for each one say where it is."""
    data = icon.read_bytes()
    count = struct.unpack("<H", data[4:6])[0]
    size, start = max(struct.unpack("<II", data[6 + 16 * i + 8 : 6 + 16 * i + 16]) for i in range(count))
    return data[start : start + size] in program.read_bytes()


def find_problems(folder, kind, edition):
    """All that is wrong, as lines of text."""
    native = [f"{edition.program}.exe", *NATIVE]
    managed = [f"{edition.program}.dll", f"Modules.{edition.kind}.dll", *MANAGED]
    problems = [f"{name} is missing." for name in native + managed if not (folder / name).is_file()]
    problems += [f"{name} is not for {kind}." for name in native if (folder / name).is_file() and machine_of(folder / name) != MACHINES[kind]]
    strangers = sorted(p.name for p in folder.rglob("*") if p.suffix in (".dylib", ".so"))
    problems += [f"{name} is not for Windows." for name in strangers]
    tools = sorted({p.name for p in folder.rglob("*") if p.name in ("node.exe", "npm.cmd", "node_modules")})
    program, icon = folder / f"{edition.program}.exe", edition.folder / "Program.ico"
    if program.is_file() and icon.is_file() and not has_icon(program, icon):
        problems.append(f"{program.name} does not have the icon of the edition.")
    return problems + [f"{name} is only for building and does not belong to the program." for name in tools]


if __name__ == "__main__":
    found = find_problems(Path(sys.argv[1]), sys.argv[2], editions.find(sys.argv[3]))
    size = sum(p.stat().st_size for p in Path(sys.argv[1]).rglob("*") if p.is_file()) // 1_000_000
    print("\n".join(found) if found else f"ok: Windows app for {sys.argv[2]}, {size} MB")
    sys.exit(1 if found else 0)
