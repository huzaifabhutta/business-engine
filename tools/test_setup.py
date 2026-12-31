"""What must never be lost from Setup.exe."""

import re
import tempfile
import unittest
from pathlib import Path

import check_setup
import editions

SCRIPT = check_setup.SCRIPT.read_text()


class SetupScript(unittest.TestCase):
    def test_the_script_installs_everything_and_removing_it_keeps_the_records(self):
        self.assertEqual([], check_setup.script_problems(SCRIPT))

    def test_each_missing_part_is_noticed(self):
        for what, pattern in check_setup.WANTED.items():
            with self.subTest(what):
                self.assertIn(f"Setup.exe does not install {what}.", check_setup.script_problems(re.sub(pattern, "nothing", SCRIPT)))

    def test_whatever_would_delete_records_is_noticed(self):
        for line in [r'RMDir /r "$APPDATA\${NAME}"', r'Delete "$APPDATA\${NAME}\site.db"', r'RMDir /r "$INSTDIR"', r'RMDir /r "$PROGRAMFILES64"']:
            with self.subTest(line):
                self.assertNotEqual([], check_setup.script_problems(SCRIPT.replace('  RMDir "$INSTDIR"\n', f"  {line}\n")))

    def test_the_service_cannot_change_the_launcher_that_checks_updates(self):
        granted = re.findall(r'icacls\.exe" "([^"]+)"', SCRIPT)
        self.assertEqual([r"$INSTDIR\versions", r"$APPDATA\${NAME}"], granted)

    def test_a_file_that_was_not_packed_is_noticed(self):
        with tempfile.TemporaryDirectory() as folder:
            stage = Path(folder)
            (stage / "Business Engine.exe").write_bytes(b"MZ" + bytes(100))
            problems = check_setup.content_problems(stage, 'File: "other.dll" [compress] 1/2 bytes\nFile: "more.dll" 1 bytes\nFile: "nsExec.dll"->"$PLUGINSDIR" 1 bytes\n', "1.0.0", "x64", editions.find("Restaurant"))
            self.assertIn("2 files were packed instead of 1.", problems)
            self.assertIn("The launcher is not for x64.", problems)


if __name__ == "__main__":
    unittest.main()
