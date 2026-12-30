---
name: build-plan
description: Builds the Business Engine plans task by task, with our design rules, C# conventions, tests and commit checks. Use whenever code in this repository is written, changed, reviewed or committed, and when the owner says "continue the plans", "next plan", "start building" or names a plan number.
---

# Build a plan

The hooks block a bad commit, but they cannot judge design. That is what this skill is for. Follow it for every task, also when the change looks small.

## 1. Before a plan

1. `python3 plans/plan.py next`, then `python3 plans/plan.py start NNN`.
2. Read the plan, the specification sections it touches, its requirement IDs in `docs/TECHNICAL-REQUIREMENTS.md`, and `docs/CONVENTIONS.md`. Read them again even if they were read before: they may have changed.
3. Write `## Design` in the plan, at most 15 lines: which types are added, in which library, what each is responsible for, and what is deliberately not built.
4. Write `## Tasks`. Each task is one small step that can be committed alone, usually under 300 changed lines, with its own ACs:

```
### T1 Short name
- [ ] T1.1: something that can be seen to be true or false
```

Together the tasks must cover every plan AC.

## 2. Design questions, before writing code

Answer these for each task. If an answer is bad, change the design first.

- Does this rule belong in `Engine.Core`, or is it storage, screen or module work?
- Would a clothing shop or pharmacy need a change here? If yes, it is not general enough. If only one business type needs it, it belongs in that module.
- Can a new business type, tax authority or report be added next to this without editing it?
- Who owns this data: site or cloud?
- What happens if this runs twice, is cut off halfway, or runs offline?
- Can a type make the wrong state impossible, instead of a check?
- Is there a simpler version that meets the AC? Build that one.

## 3. For each task

1. Write the tests first, from the ACs. The name is a plain sentence that says what must be true, such as `Refuses_a_return_larger_than_the_sale`. No requirement codes in tests: add the test to `docs/TRACEABILITY.md` instead. Slow tests get `[Trait("Speed", "Slow")]`.
2. See them fail for the right reason. Then write the code.
3. Review the full diff as if someone else wrote it, using section 4.
4. Tick a task AC only after it was checked.
5. Commit. The title says in plain words what changed for the people who use or read it, such as `Add employees on the branch computer`. No numbers of plans or tasks. A sentence or two below it says why, if that is not obvious. The hooks run the checks.

## 4. Review before each commit

- [ ] Names are full words from specification 4.2. No domain words in `Engine.*`
- [ ] Money and quantity use their own types. No `double`, `float`, clock or random ID in rules
- [ ] Refusals throw `RefusedException` with a fixed code. No exception is caught and ignored
- [ ] Async methods end in `Async` and pass on the `CancellationToken`
- [ ] Types are `sealed` and `internal` unless there is a reason
- [ ] No unused code, no interface with a single implementation unless it is an outside boundary, no `Helper` or `Manager`
- [ ] Tests would fail if the rule were broken. Edge cases: zero, negative, very large, empty, repeated, Urdu text
- [ ] No secret, personal data or real tax address
- [ ] Test names describe behaviour in plain words, and new proofs are in `docs/TRACEABILITY.md`
- [ ] Documents still match the code

## 5. Closing a plan

1. Check each plan AC for real, tick it, and write the command and outcome under `## Result`. Name requirements checked by hand as `Checked by hand: ABC-1`.
2. `python3 plans/plan.py done NNN`. It runs the full checks, slow tests included.
3. Tell the owner in a few plain lines what now works and what could not be checked. Continue with the next plan without asking.

## Never

- Commit a plan. Files `plans/NNN-*.md` and `plans/PRODUCT-PLAN.md` stay on this computer, and `.gitignore` leaves them out.
- Use `--no-verify`, skip or delete a failing test, or loosen an AC, a target or a check to get through.
- Tick something that was not checked.
- Push, publish, buy, or contact a real tax authority or outside service.
- Change an AC, the specification's design or a technology choice without asking the owner. Correcting a document so it matches an agreed design is fine. Record it under `## Result`.
