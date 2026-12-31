"""Checks that every program and library of ours has our signature with a trusted time, and was not changed afterwards."""

import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import editions

ROOT = Path(__file__).resolve().parent.parent
SIGNER = ROOT / ".tools/signer/osslsigncode"
TEST = "Business Engine TEST"


def our_names(root=ROOT):
    """The files that our projects make. Whatever else is packed belongs to others, and keeps their signature."""
    programs = {f"{name}{kind}" for e in editions.read_all() for name in (e.product, e.program) for kind in (".dll", ".exe")}
    return programs | {f"{project.stem}{kind}" for project in (root / "src").rglob("*.csproj") for kind in (".dll", ".exe")}


def our_files(folder):
    """Our programs and libraries in a folder, in all its folders."""
    names = our_names()
    return sorted(p for p in folder.rglob("*") if p.name in names)


def read(file):
    """What the signer says about a file."""
    test = ROOT / ".tools/test-certificate"
    trust = ["-CAfile", test / "code.pem", "-TSA-CAfile", test / "time.pem"] if (test / "time.pem").is_file() else []
    return subprocess.run([SIGNER, "verify", *trust, "-in", file], capture_output=True, text=True, errors="replace", check=False).stdout


def find_problem(name, said, for_customers):
    """What is wrong with the signature that the signer described, or None."""
    now = re.search(r"^Current message digest\s*: (\w+)", said, re.M)
    signed = re.search(r"^Calculated message digest\s*: (\w+)", said, re.M)
    subject = re.search(r"Signer's certificate:.*?Subject: ([^\n]+)", said, re.S)
    if not now or not signed:
        return f"{name} is not signed."

    # The signer says nothing about the certificate of a file that was changed.
    if now.group(1) != signed.group(1):
        return f"{name} was changed after it was signed."
    if not subject:
        return f"{name} is not signed."
    if not re.search(r"^\s*Timestamp time: \w", said, re.M):
        return f"{name} was signed without a trusted time. It would end with the certificate."
    is_test = TEST in subject.group(1)
    if for_customers and (is_test or TEST in said[said.index("Countersignatures"):].split("Serial")[0]):
        return f"{name} is signed with the certificate for tests, which no customer may get. Set SIGN_COMMAND (docs/RELEASING.md)."
    if is_test and "Signature verification: ok" not in said:
        return f"{name} has a signature that is not valid."
    return None


def find_problems(files, for_customers):
    """What is wrong with the signatures of these files."""
    with ThreadPoolExecutor(8) as pool:
        said = pool.map(read, files)
    return [problem for file, text in zip(files, said, strict=True) if (problem := find_problem(file.name, text, for_customers))]


def main(option, folder):
    """Lists our files for tools/sign.sh, or prints what is wrong with their signatures in a version for customers."""
    files = our_files(Path(folder))
    if option == "--list":
        print("\n".join(map(str, files)))
        return 0
    problems = find_problems(files, for_customers=option == "--customers")
    print("\n".join(problems) or f"ok: {len(files)} signatures")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:]))
