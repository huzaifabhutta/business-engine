"""Starts the site program of an edition with its demonstration, and asks it which business it has."""

import json
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path

import editions


def main(folder, kind):
    """Prints what is wrong."""
    edition, data = editions.find(kind), Path(tempfile.mkdtemp())
    dotnet = shutil.which("dotnet") or Path.home() / ".dotnet/dotnet"
    program = subprocess.Popen([dotnet, Path(folder) / "App.Site.dll", "--demo", "--data", data, "--address", "http://127.0.0.1:0"], stdout=subprocess.PIPE, text=True)
    try:
        address = next((line.split("Ready at ")[1].strip().rstrip("/") for line in program.stdout if "Ready at " in line), None)
        if not address:
            print(f"The {kind} edition does not start.")
            return 1
        kinds = list(json.load(urllib.request.urlopen(f"{address}/screens/businesses.json", timeout=10)))
        if kinds != [kind.lower()]:
            print(f"The {kind} edition has the pages of {kinds}.")
            return 1
        for page in ("/", "/office", "/screens/shared/words.js", f"/screens/businesses/{kind.lower()}/words.js"):
            with urllib.request.urlopen(address + page, timeout=10) as answer:
                if not answer.read():
                    print(f"The page {page} of the {kind} edition is empty.")
                    return 1
        print(f"ok: the {kind} edition runs as {edition.product}")
        return 0
    finally:
        program.kill()
        program.wait()
        shutil.rmtree(data, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
