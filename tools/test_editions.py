"""What the editions share on one computer, and what the check of a finished program must find."""

import tempfile
import unittest
from dataclasses import replace
from pathlib import Path

import check_edition
import check_windows_app
import editions

EVERY = editions.read_all(editions.SHIPPED, editions.FOR_TESTS)
RESTAURANT, KIOSK = editions.find("Restaurant"), editions.find("Kiosk")


class Editions(unittest.TestCase):
    def test_two_editions_share_nothing_on_one_computer(self):
        self.assertEqual([], editions.problems(EVERY))

    def test_a_name_or_a_port_that_is_taken_is_noticed(self):
        same = replace(KIOSK, program=RESTAURANT.program, port=RESTAURANT.port + 10)
        found = editions.problems([RESTAURANT, same])
        self.assertIn("Two editions have the program BusinessEngine.", found)
        self.assertIn("Two editions use port 5090.", found)

    def test_the_first_edition_keeps_the_names_that_are_installed_already(self):
        self.assertEqual(("Business Engine", "BusinessEngine", [5080, 5443, 5081, 5444, 5090, 5453]), (RESTAURANT.product, RESTAURANT.program, RESTAURANT.ports))

    def test_whatever_belongs_to_another_edition_is_found(self):
        self.assertEqual([], self.look({"Modules.Kiosk.dll": b"", "App.Screens.dll": b"Pages/react/office.js"}))
        self.assertEqual(["Modules.Kiosk.dll is missing."], self.look({}))
        self.assertEqual(["Demo.Restaurant.dll belongs to another edition."], self.look({"Modules.Kiosk.dll": b"", "Demo.Restaurant.dll": b""}))
        self.assertEqual(["Modules.SelfOrdering.dll is a part that this edition does not have."], self.look({"Modules.Kiosk.dll": b"", "Modules.SelfOrdering.dll": b""}))
        self.assertEqual(["App.Screens.dll contains a page of Restaurant."], self.look({"Modules.Kiosk.dll": b"", "App.Screens.dll": b"Pages/react/restaurant/menu.js"}))
        self.assertEqual(["App.Desk.dll contains words of Restaurant."], self.look({"Modules.Kiosk.dll": b"", "App.Desk.dll": b'{"action.restaurant.save-dish":["x"]}'}))

    def test_an_edition_without_one_of_its_own_parts_is_noticed(self):
        with tempfile.TemporaryDirectory() as folder:
            (Path(folder) / "Modules.Restaurant.dll").write_bytes(b"")
            self.assertEqual(["Modules.SelfOrdering.dll is missing."], check_edition.find_problems(Path(folder), RESTAURANT, EVERY))

    def test_a_program_without_the_icon_of_its_edition_is_noticed(self):
        icon = (RESTAURANT.folder / "Program.ico").read_bytes()
        with tempfile.TemporaryDirectory() as folder:
            program = Path(folder) / "BusinessEngine.exe"
            program.write_bytes(b"MZ" + icon)
            self.assertTrue(check_windows_app.has_icon(program, RESTAURANT.folder / "Program.ico"))
            program.write_bytes(b"MZ" + icon[: len(icon) // 3])
            self.assertFalse(check_windows_app.has_icon(program, RESTAURANT.folder / "Program.ico"))

    def look(self, files):
        with tempfile.TemporaryDirectory() as folder:
            for name, data in files.items():
                (Path(folder) / name).write_bytes(data)
            return check_edition.find_problems(Path(folder), KIOSK, EVERY)


if __name__ == "__main__":
    unittest.main()
