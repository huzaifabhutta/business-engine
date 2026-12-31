"""Checks a finished Setup.exe: that everything was packed, that each program is signed, and that removing it keeps the records."""

import re
import sys
from pathlib import Path

import check_signatures
import check_windows_app
import editions

ROOT = Path(__file__).resolve().parent.parent
SCRIPT = ROOT / "tools/setup/setup.nsi"
SOURCE = b"/business-engine/"  # Its private address contains this. Libraries of others name their own.
WANTED = {
    "the service": r'sc\.exe" create .*--service',
    "few rights for the service": r'obj= "NT AUTHORITY\\LocalService"',
    "the start with the computer": r"start= auto",
    "the start after a crash": r'sc\.exe" failure',
    "the right to start and stop it": r"\(A;;CCLCSWRPWPLOCRRC;;;IU\)",
    "the ports in the firewall, only for private networks": r"add rule .*localport=\$\{PORTS\} profile=private,domain",
    "closed records": r'\$APPDATA\\\$\{NAME\}" /inheritance:r',
    "the trial of the new version": r'--use \$\{VERSION\}',
    "the start menu": r'CreateShortcut "\$SMPROGRAMS',
    "the demonstration beside the real business": r'CreateShortcut "\$SMPROGRAMS\\\$\{PRODUCT\} Demonstration\.lnk" .*--demo --address http://127\.0\.0\.1:\$\{DEMO_PORT\}',
    "the desktop": r'CreateShortcut "\$DESKTOP',
    "the list of programs of Windows": r'"UninstallString"',
}


def section(script, name):
    """The commands of a section, without comments."""
    body = re.search(rf'^Section "{name}"$(.*?)^SectionEnd$', script, re.M | re.S).group(1)
    return [line.strip() for line in body.splitlines() if line.strip() and not line.strip().startswith(";")]


def script_problems(script):
    """What the script forgets, or deletes although it must not."""
    install = "\n".join(section(script, "Install"))
    problems = [f"Setup.exe does not install {what}." for what, pattern in WANTED.items() if not re.search(pattern, install)]
    removing = [line for line in section(script, "Uninstall") if not line.startswith("MessageBox")]
    problems += [f"Removing the program touches the records: {line}" for line in removing if "$APPDATA" in line]
    problems += [f"Removing the program deletes too much: {line}" for line in removing if re.match(r"RMDir\s+/r", line) and line != 'RMDir /r "$INSTDIR\\versions"']
    return problems


def packed_files(log):
    """The names that the builder says it packed. Its own helpers have an arrow behind them."""
    return re.findall(r'^File: "([^"]+)"(?!->)', log, re.M)


def content_problems(stage, log, version, kind, edition):
    """What is missing in the folder that was packed, or was not packed."""
    program = stage / f"{edition.product}.exe"
    if not program.is_file():
        return ["The launcher is missing."]
    problems = [] if check_windows_app.machine_of(program) == check_windows_app.MACHINES[kind] else [f"The launcher is not for {kind}."]
    problems += check_windows_app.find_problems(stage / "versions" / version, kind, edition)
    wanted = sorted(p.name for p in stage.rglob("*") if p.is_file())
    packed = sorted(packed_files(log))
    return problems + ([] if packed == wanted else [f"{len(packed)} files were packed instead of {len(wanted)}."])


def main(file, stage, log, version, kind, name, option=""):
    """Prints what is wrong."""
    file, stage, data = Path(file), Path(stage), Path(file).read_bytes()
    problems = script_problems(SCRIPT.read_text()) + content_problems(stage, Path(log).read_text(errors="replace"), version, kind, editions.find(name))
    signed = [file, stage.with_name(f"{stage.name}-uninstaller.exe"), *check_signatures.our_files(stage)]
    problems += check_signatures.find_problems(signed, for_customers=option == "--customers")
    problems += [] if b"requireAdministrator" in data else ["Setup.exe does not ask for the rights that it needs."]
    problems += [] if version.encode("utf-16-le") in data else ["Setup.exe does not name its version."]
    problems += [f"{p.name} names a folder of this computer." for p in stage.rglob("*") if p.suffix in (".dll", ".exe", ".pdb") and str(ROOT).encode() in p.read_bytes()]
    problems += [f"{p.name} names the address of the source." for p in stage.rglob("*") if p.suffix in (".dll", ".exe", ".pdb") and SOURCE in p.read_bytes()]
    print("\n".join(problems) if problems else f"ok: {file.name}, {len(data) // 1_000_000} MB")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
