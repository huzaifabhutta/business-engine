#!/usr/bin/env python3
"""Picks, starts and closes plans. See README.md."""
import pathlib
import re
import subprocess
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent
REQUIREMENTS = ROOT / "docs" / "TECHNICAL-REQUIREMENTS.md"
TRACEABILITY = ROOT / "docs" / "TRACEABILITY.md"
STATUSES = {"todo", "doing", "waiting", "done"}
NOT_PLANNED = set()  # Requirement IDs left out on purpose


class Task:
    def __init__(self, number, title, body):
        self.number, self.title = number, title
        self.open = re.findall(r"^- \[ \] (T\d+\.\d+: .+)$", body, re.M)
        self.criteria = len(re.findall(r"^- \[[ x]\] T\d+\.\d+:", body, re.M))

    def finished(self):
        return self.criteria > 0 and not self.open


class Plan:
    def __init__(self, path):
        self.path, self.id, self.text = path, path.name[:3], path.read_text()
        self.title = self.text.splitlines()[0].lstrip("# ")
        self.status = self.field("Status")
        self.depends = re.findall(r"\d{3}", self.field("Depends on"))
        self.requirements = set(re.findall(r"[A-Z]{3}-\d+", self.field("Requirements")))
        self.needs = self.field("Needs from owner")
        self.ticked = len(re.findall(r"^- \[x\] AC-", self.text, re.M))
        self.criteria = len(re.findall(r"^- \[[ x]\] AC-", self.text, re.M))

    def field(self, name):
        match = re.search(rf"^{name}: (.+)$", self.text, re.M)
        return match[1].strip() if match else ""

    def section(self, name):
        match = re.search(rf"^## {name}\n(.*?)(?=^## |\Z)", self.text, re.M | re.S)
        return match[1].strip() if match else ""

    def result(self):
        return self.section("Result")

    def tasks(self):
        parts = re.split(r"^### T(\d+) (.+)$", self.section("Tasks"), flags=re.M)[1:]
        return [Task(int(n), title, body) for n, title, body in zip(parts[::3], parts[1::3], parts[2::3])]

    def set_status(self, status):
        self.text = re.sub(r"^Status: .+$", f"Status: {status}", self.text, count=1, flags=re.M)
        self.path.write_text(self.text)
        self.status = status


def load():
    return {p.name[:3]: Plan(p) for p in sorted(HERE.glob("[0-9][0-9][0-9]-*.md"))}


def unfinished(plan, plans):
    return [d for d in plan.depends if d not in plans or plans[d].status != "done"]


def pick(plans):
    doing = [p for p in plans.values() if p.status == "doing"]
    ready = [p for p in plans.values() if p.status == "todo" and not unfinished(p, plans)]
    return (doing + ready + [None])[0]


def show_next(plans):
    plan = pick(plans)
    if plan:
        print(f"NEXT: {plan.title}  ({plan.path.name}, {plan.ticked}/{plan.criteria} criteria)")
    elif all(p.status == "done" for p in plans.values()):
        print("ALL PLANS ARE DONE")
    else:
        print("NOTHING CAN START. Waiting for the owner:")
        for p in plans.values():
            if p.status == "waiting" and not unfinished(p, plans):
                print(f"  {p.title}: {p.needs}")


def problems(plans):
    found = []
    for p in plans.values():
        if p.status not in STATUSES:
            found.append(f"{p.id}: unknown status '{p.status}'")
        if "## Problem" not in p.text or p.criteria == 0:
            found.append(f"{p.id}: has no problem or no acceptance criteria")
        found += [f"{p.id}: depends on {d}, which is not an earlier plan" for d in p.depends if d not in plans or d >= p.id]
        if p.status == "done":
            found += [f"{p.id}: {reason}" for reason in blockers(p, plans)]
    if sum(p.status == "doing" for p in plans.values()) > 1:
        found.append("more than one plan is being worked on")
    known = set(re.findall(r"^\| ([A-Z]{3}-\d+) \|", REQUIREMENTS.read_text(), re.M))
    planned = set().union(*(p.requirements for p in plans.values()))
    found += [f"{r}: in no plan" for r in sorted(known - planned - NOT_PLANNED)]
    found += [f"{r}: in a plan, but not in the requirements" for r in sorted(planned - known)]
    found += [f"{r}: in the traceability table, but not in the requirements" for r in sorted(set(proofs()) - known)]
    found += traceability_problems(proofs(), *test_names())
    return found


def proofs():
    """The tests that prove each requirement, from the traceability table."""
    rows = re.findall(r"^\| ([A-Z]{3}-\d+) \| (.+) \|$", TRACEABILITY.read_text(), re.M)
    return {requirement: tests.split(", ") for requirement, tests in rows}


def test_names():
    sources = "\n".join(f.read_text() for f in (ROOT / "tests").rglob("*.cs"))
    return set(re.findall(r"^\s*public (?:async Task|void) (\w+)\(", sources, re.M)), sources


def traceability_problems(table, names, sources):
    found = [f"{r}: test '{t}' does not exist" for r, tests in table.items() for t in tests if t not in names]
    codes = {code[:3] for code in table}
    if codes and (match := re.search(rf"\b(?:{'|'.join(sorted(codes))})[-_]\d+\b", sources)):
        found.append(f"a test contains the requirement code {match[0]}. Describe it in words, and use docs/TRACEABILITY.md")
    return found


def checked_by_hand(plans):
    lines = [line for p in plans.values() for line in p.result().splitlines() if "Checked by hand:" in line]
    return set(re.findall(r"[A-Z]{3}-\d+", " ".join(lines)))


def untested(ids, plans):
    missing = set(ids) - set(proofs()) - checked_by_hand(plans)
    return sorted(missing, key=lambda i: (i[:3], int(i[4:])))


def commit_problem(message, plans, staged):
    header = message.splitlines()[0] if message.strip() else ""
    if len(header) > 72:
        return "the first line is longer than 72 characters"
    code = [f for f in staged if f.startswith(("src/", "tests/"))]
    if match := re.match(r"(\d{3})-T(\d+): [A-Z]", header):
        plan = plans.get(match[1])
        task = next((t for t in plan.tasks() if t.number == int(match[2])), None) if plan else None
        if not task:
            return f"plan {match[1]} has no task T{match[2]}"
        if plan.status != "doing":
            return f"plan {plan.id} is {plan.status}, not doing"
        if not plan.section("Design"):
            return f"plan {plan.id} has no design"
        if not task.finished():
            return f"T{task.number} has unticked criteria: " + "; ".join(task.open)
        return None
    if match := re.match(r"(\d{3}): Close plan", header):
        plan = plans.get(match[1])
        return None if plan and plan.status == "done" else f"plan {match[1]} is not done"
    if re.match(r"fix: [A-Z]", header):
        return None if any(f.startswith("tests/") for f in staged) else "a fix needs a test that failed before it"
    if re.match(r"(docs|process): [A-Z]", header):
        return "code must be committed under a task, such as 002-T1: ..." if code else None
    return "start with 'NNN-Tn: ', 'NNN: Close plan', 'fix: ', 'docs: ' or 'process: ', then a capital letter"


def blockers(plan, plans):
    reasons = [f"plan {d} is not done" for d in unfinished(plan, plans)]
    if plan.ticked < plan.criteria:
        reasons.append(f"{plan.criteria - plan.ticked} criteria are not ticked")
    if plan.result() in ("", "_Not started._"):
        reasons.append("the result is empty")
    if not plan.section("Design"):
        reasons.append("it has no design")
    if not plan.tasks():
        reasons.append("it has no tasks")
    reasons += [f"task T{t.number} is not finished" for t in plan.tasks() if not t.finished()]
    if missing := untested(plan.requirements, plans):
        reasons.append("no test or hand check names " + ", ".join(missing))
    return reasons


def main(args):
    plans = load()
    command = args[0] if args else "status"
    if command == "status":
        for p in plans.values():
            print(f"{p.status:8} {p.ticked}/{p.criteria}  {p.title}")
        show_next(plans)
    elif command == "next":
        show_next(plans)
    elif command == "task":
        plan = pick(plans)
        task = next((t for t in plan.tasks() if not t.finished()), None) if plan else None
        print(f"{plan.id}-T{task.number}: {task.title}\n  " + "\n  ".join(task.open) if task else "No open task")
    elif command == "coverage":
        must = re.findall(r"^\| ([A-Z]{3}-\d+) \|.*\| Must (?:\||$)", REQUIREMENTS.read_text(), re.M)
        missing = untested(must, plans)
        print(f"{len(must) - len(missing)} of {len(must)} Must requirements are tested or checked by hand. Missing:")
        print("  " + ", ".join(missing))
    elif command == "commit-msg" and len(args) == 2:
        staged = subprocess.run(["git", "diff", "--cached", "--name-only"], cwd=ROOT, capture_output=True, text=True, check=True)
        if problem := commit_problem(pathlib.Path(args[1]).read_text(), plans, staged.stdout.split()):
            print(f"COMMIT BLOCKED: {problem}")
            return 1
    elif command == "check":
        found = problems(plans)
        print("\n".join(found) or f"{len(plans)} plans, {sum(p.criteria for p in plans.values())} criteria, no problems")
        return 1 if found else 0
    elif command in ("start", "done") and len(args) == 2 and args[1] in plans:
        plan = plans[args[1]]
        if command == "start":
            other = [p.id for p in plans.values() if p.status == "doing" and p is not plan]
            reasons = [f"plan {d} is not done" for d in unfinished(plan, plans)] + [f"plan {o} is still being worked on" for o in other]
            if plan.status not in ("todo", "doing"):
                reasons.append(f"its status is {plan.status}")
        else:
            reasons = blockers(plan, plans)
            if plan.status != "doing":
                reasons.append(f"its status is {plan.status}, not doing")
        if command == "done" and not reasons and subprocess.run(["./check.sh", "--full"], cwd=ROOT).returncode:
            reasons.append("./check.sh --full failed")
        if reasons:
            print(f"REFUSED {plan.id}: " + "; ".join(reasons))
            return 1
        plan.set_status("doing" if command == "start" else "done")
        print(f"{plan.status.upper()}: {plan.title}")
        if command == "done":
            show_next(plans)
    else:
        print("Use: status | next | task | check | coverage | start NNN | done NNN")
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
