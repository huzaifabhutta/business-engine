"""The commit and closing rules are only worth something if they really refuse."""
import pathlib
import unittest

import plan as subject

TEXT = """# 001 Example

Status: {status}
Depends on: none
Requirements: none
Needs from owner: none

## Problem

Something.

## Design

A design.

## Tasks

### T1 Finished
- [x] T1.1: yes

### T2 Open
- [x] T2.1: yes
- [ ] T2.2: not yet

## Acceptance criteria

- [x] AC-1: yes

## Result

Checked.
"""


class FakeFile:
    name = "001-example.md"

    def __init__(self, text):
        self.text = text

    def read_text(self):
        return self.text


def plans(status="doing", text=TEXT):
    return {"001": subject.Plan(FakeFile(text.format(status=status)))}


class CommitRules(unittest.TestCase):
    def refused(self, message, *staged):
        return subject.commit_problem(message, list(staged))

    def test_a_title_that_says_what_changed_is_accepted(self):
        self.assertIsNone(self.refused("Add employees on the branch computer\n\nMore words.", "src/a.cs"))
        self.assertIsNone(self.refused("Describe Windows set-up", "docs/a.md"))

    def test_numbers_of_plans_and_tasks_are_refused(self):
        for title in ("001-T1: Add something new", "001: Close plan now", "Finish T2 of the team", "Close plan 031 at last", "Tick AC-3 for employees"):
            self.assertIn("without the number", self.refused(title), title)

    def test_titles_that_say_nothing_are_refused(self):
        for title in ("", "stuff", "Update files", "fix the bill total", "Add employees to it.", "Add a " + "x" * 80):
            self.assertIsNotNone(self.refused(title), title)

    def test_plans_are_never_committed(self):
        for name in ("plans/031-team.md", "plans/PRODUCT-PLAN.md"):
            self.assertIn("stay on this computer", self.refused("Describe the next steps", name))
        self.assertIsNone(self.refused("Explain how plans work", "plans/README.md", "plans/plan.py"))

    def test_a_fix_needs_a_test(self):
        self.assertIsNotNone(self.refused("Fix the total of a bill", "src/a.cs"))
        self.assertIsNone(self.refused("Fix the total of a bill", "src/a.cs", "tests/a.cs"))


class TestNames(unittest.TestCase):
    def test_a_proof_must_exist(self):
        self.assertEqual(
            ["CAL-1: test 'Gone' does not exist"],
            subject.traceability_problems({"CAL-1": ["Rounds_up", "Gone"]}, {"Rounds_up"}, "Rounds_up"))

    def test_requirement_codes_are_not_allowed_in_tests(self):
        for source in ("public void CAL_1()", '[Trait("Requirement", "CAL-1")]'):
            self.assertEqual(1, len(subject.traceability_problems({"CAL-1": ["A"]}, {"A"}, source)), source)


class ClosingRules(unittest.TestCase):
    def test_open_tasks_block_closing(self):
        found = plans()
        self.assertEqual(["task T2 is not finished"], subject.blockers(found["001"], found))

    def test_untested_requirements_block_closing(self):
        found = plans(text=TEXT.replace("Requirements: none", "Requirements: ZZZ-1"))
        self.assertIn("no test or hand check names ZZZ-1", subject.blockers(found["001"], found))

    def test_a_named_hand_check_counts(self):
        text = TEXT.replace("Requirements: none", "Requirements: ZZZ-1").replace("Checked.", "Checked by hand: ZZZ-1")
        found = plans(text=text)
        self.assertEqual(["task T2 is not finished"], subject.blockers(found["001"], found))

    def test_a_plan_without_design_or_tasks_cannot_close(self):
        text = TEXT[: TEXT.index("## Design")] + TEXT[TEXT.index("## Acceptance") :]
        found = plans(text=text)
        self.assertEqual(["it has no design", "it has no tasks"], subject.blockers(found["001"], found))


if __name__ == "__main__":
    unittest.main()
