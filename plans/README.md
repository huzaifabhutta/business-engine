# Plans

Each file is one plan with a **Problem** and **acceptance criteria** (AC). Plans are done in order, and the next one is picked automatically.

```
python3 plans/plan.py status      where everything stands
python3 plans/plan.py next        the next plan that can be done
python3 plans/plan.py start 001   mark a plan as being worked on
python3 plans/plan.py done 001    close it, then show the next one
python3 plans/plan.py check       check that the plans are complete and consistent
```

`python3 plans/plan.py task` and `coverage` show the next small task, and which requirements have no test yet.

`done` refuses while an AC or task is unticked, there is no design or result, a requirement has no test, an earlier plan is unfinished, or `./check.sh --full` fails.

## Tasks and commits

A plan is divided into small tasks with their own ACs **when it starts**, not earlier, so the tasks can use what the previous plans taught us. Each finished task is one commit.

**Plans stay on the computer where they are written.** Git ignores new ones, and the hook refuses them. The title of a commit says what changed, for somebody who does not know the plans: `Add employees on the branch computer`, not a number. A commit that begins with `Fix` also needs a test that failed before.

The hooks in `.githooks` run `./check.sh` and refuse anything else. After cloning, switch them on with `git config core.hooksPath .githooks`.

## Status

| Status | Meaning |
|---|---|
| `todo` | Can start when the plans it depends on are done |
| `doing` | Being worked on. Only one at a time |
| `waiting` | Needs something from the owner, named in the plan. Skipped until that arrives, then set to `todo` |
| `done` | Every AC is ticked, with proof in *Result* |

## Rules for finishing a plan

1. Tick an AC only after it was checked. Write the command and outcome under *Result*.
2. Never weaken or remove an AC to finish a plan. If one is wrong, ask the owner.
3. Something that could not be checked stays unticked, with the reason.
4. Run `./check.sh` with everything passing before closing.
5. If work shows that the specification is wrong, change the document in the same plan and say so in *Result*.

## Stages

| Plans | Gives |
|---|---|
| 001-004 | Engine core: bills, returns, closing, receipts |
| 005-010 | Working engine: storage, staff, modules, reports, API |
| 011-013 | **Restaurant system to try in a browser** |
| 014-017 | Several branches, cloud and owner's report |
| 018-021 | Punjab tax, backups, Windows app, updates |
| 022-025 | Real hardware, PRA, hosting and trials. Need the owner |
| 026-027 | **Guests order from their phone by QR code.** Picked after 021, while 022-025 wait |
| 028-029 | Encrypted tablets, and screens that are easier to use |
| 030 | What works and what does not, in plain sentences |

Not planned yet: online payment by guests, online store, delivery, pharmacy, mart, clothing, and other provinces.
