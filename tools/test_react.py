"""What must stay true about the way the React pages are built."""

import json
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

import check_packages
import check_windows_app
import editions

ROOT = Path(__file__).resolve().parent.parent
DOTNET = shutil.which("dotnet") or str(Path.home() / ".dotnet/dotnet")


def build(target, path=None):
    """Only the step of the usual build that makes the React pages."""
    environment = {**os.environ, "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1", **({"PATH": path} if path is not None else {})}
    return subprocess.run([DOTNET, "msbuild", "src/Shared/App.Screens", "-t:BuildReactPages", f"-p:ReactTarget={target}/", "-v:minimal", "-nologo", "-nodeReuse:false"],
                          cwd=ROOT, env=environment, capture_output=True, text=True, timeout=60)


class ReactBuild(unittest.TestCase):
    def test_a_missing_node_is_named_with_what_to_do(self):
        with tempfile.TemporaryDirectory() as folder:
            # A computer with nothing but a shell.
            (Path(folder) / "sh").symlink_to(shutil.which("sh"))
            result = build(folder, path=folder)
            self.assertNotEqual(0, result.returncode)
            self.assertIn("Node.js is missing. It is needed to build the pages, not to run the program. Install version 24", result.stdout)

    def test_a_node_that_is_too_old_is_named_with_its_version(self):
        old = "data:text/javascript,Object.defineProperty(process,'versions',{value:{...process.versions,node:'20.1.0'}})"
        result = subprocess.run(["node", "--import", old, str(check_packages.WEB / "build.mjs"), "/nowhere"], capture_output=True, text=True, timeout=60)
        self.assertEqual(1, result.returncode)
        self.assertIn("Node.js 20.1.0 is too old. Install version 24 or later", result.stderr)

    def test_nothing_is_built_again_if_nothing_changed(self):
        with tempfile.TemporaryDirectory() as folder:
            done = Path(folder) / "built.txt"
            self.assertEqual(0, build(folder).returncode)
            self.assertTrue((Path(folder) / "pages/settings.js").is_file())
            before = done.read_text()
            self.assertEqual(0, build(folder).returncode)
            self.assertEqual(before, done.read_text())

    def test_each_kind_of_mistake_stops_the_type_check(self):
        source = check_packages.WEB / "src/shared"
        good = f'import {{ ask, send }} from "{source}/engine";\nimport {{ t }} from "{source}/words";\nvoid send("SignIn", {{ pin: "2468" }}).then(r => r.status === "Locked");\nvoid ask("ListDevices").then(d => d[0]?.name);\nt("save");\n'
        mistakes = {
            "a command that the engine does not know": 'void send("SingIn", { pin: "2468" });',
            "a query that the engine does not know": 'void ask("ListDevice");',
            "a wrong type": 'void send("SignIn", { pin: 2468 });',
            "a missing part": 'void send("ApproveDevice", { stationCode: null });',
            "a value that never comes": 'void ask("ListDevices").then(d => d[0]?.state === "Gone");',
            "a word that is in no list": 't("no-such-word");',
        }
        with tempfile.TemporaryDirectory() as folder:
            def errors(files):
                for name, text in files.items():
                    (Path(folder) / name).write_text(text)
                (Path(folder) / "tsconfig.json").write_text(json.dumps({"extends": str(check_packages.WEB / "tsconfig.json"), "include": ["*.ts"]}))
                answer = subprocess.run(["node", str(check_packages.WEB / "node_modules/typescript/bin/tsc"), "--project", folder, "--pretty", "false"], capture_output=True, text=True, timeout=60)
                return re.findall(r"(\w+)\.ts\(\d+,\d+\): error", answer.stdout), answer.stdout

            self.assertEqual([], errors({"good.ts": good})[0], errors({"good.ts": good})[1])
            wrong, said = errors({f"wrong{i}.ts": good + line for i, line in enumerate(mistakes.values())})
            for i, what in enumerate(mistakes):
                with self.subTest(what):
                    self.assertIn(f"wrong{i}", wrong, said)


class Packages(unittest.TestCase):
    def test_every_package_has_a_fixed_version_and_a_licence_that_allows_selling(self):
        self.assertEqual(0, check_packages.main(""))

    def test_a_loose_version_a_strange_licence_and_a_strange_place_are_noticed(self):
        good = {"license": "MIT", "integrity": "sha512-x", "resolved": "https://registry.npmjs.org/a.tgz"}
        lock = {"packages": {"": {}, "node_modules/a": good, "node_modules/b": {**good, "license": "GPL-3.0"}, "node_modules/c": {**good, "license": "MPL-2.0"},
                             "node_modules/d": {**good, "license": "MPL-2.0", "dev": True}, "node_modules/e": {**good, "resolved": "https://example.com/e.tgz"}}}
        found = check_packages.find_problems({"dependencies": {"a": "^1.0.0", "b": "1.2.3"}}, lock)
        self.assertEqual(["a", "b", "c", "e"], [line.split()[0] for line in found])

    def test_only_serious_weaknesses_are_a_problem_and_no_answer_is_told_apart(self):
        answer = json.dumps({"vulnerabilities": {"a": {"severity": "moderate"}, "b": {"severity": "critical"}}})
        self.assertEqual(["b has a known weakness (critical)."], check_packages.weaknesses(answer))
        self.assertIsNone(check_packages.weaknesses("no network"))
        self.assertIsNone(check_packages.weaknesses('{"error": {"code": "ENOTFOUND"}}'))

    def test_node_in_the_program_for_customers_is_noticed(self):
        with tempfile.TemporaryDirectory() as folder:
            (Path(folder) / "node.exe").write_bytes(b"MZ")
            (Path(folder) / "node_modules").mkdir()
            found = check_windows_app.find_problems(Path(folder), "x64", editions.find("Restaurant"))
            self.assertIn("node.exe is only for building and does not belong to the program.", found)
            self.assertIn("node_modules is only for building and does not belong to the program.", found)


if __name__ == "__main__":
    unittest.main()
