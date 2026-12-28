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
    def refused(self, message, staged=(), **kwargs):
        return subject.commit_problem(message, plans(**kwargs), list(staged))

    def test_a_finished_task_can_be_committed(self):
        self.assertIsNone(self.refused("001-T1: Add something", ["src/a.cs"]))

    def test_an_open_task_is_refused_and_named(self):
        self.assertIn("T2.2", self.refused("001-T2: Add something"))

    def test_unknown_tasks_and_plans_are_refused(self):
        self.assertIsNotNone(self.refused("001-T9: Add something"))
        self.assertIsNotNone(self.refused("009-T1: Add something"))

    def test_a_task_needs_a_plan_in_progress_with_a_design(self):
        self.assertIsNotNone(self.refused("001-T1: Add something", status="todo"))
        self.assertIsNotNone(self.refused("001-T1: Add something", text=TEXT.replace("A design.", "")))

    def test_code_cannot_hide_behind_docs_or_process(self):
        self.assertIsNotNone(self.refused("docs: Update", ["src/a.cs"]))
        self.assertIsNone(self.refused("docs: Update", ["docs/a.md"]))

    def test_a_fix_needs_a_test(self):
        self.assertIsNotNone(self.refused("fix: Repair it", ["src/a.cs"]))
        self.assertIsNone(self.refused("fix: Repair it", ["src/a.cs", "tests/a.cs"]))

    def test_other_messages_are_refused(self):
        for message in ("", "stuff", "001-T1: lower case", "001-T1: X" + "x" * 80):
            self.assertIsNotNone(self.refused(message), message)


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
