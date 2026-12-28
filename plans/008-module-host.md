# 008 Module system

Status: done
Depends on: 007
Requirements: MOD-1, MOD-2, MOD-3, MOD-5, MOD-6, MOD-7, CMD-7, RPT-6, RPT-7, RPT-8
Needs from owner: none

## Problem

The engine is only worth having if a new business type can be added without changing it. That must be proven early, not assumed.

## What to build

- Module registration: sale checks, event handlers, attributes, labels, permissions, receipt notes, reports and own tables
- Switching modules on and off for each business
- A shared set of tests that every module must pass
- A small sample clothing module, used only in tests

## Design

- `ModuleHost` gets all modules when the program starts. It stops the start-up if a name, version or addition is wrong.
- The settings of a business list its modules. Each command looks them up once, so switching works at once and needs no new program.
- A business that uses a module this program does not have is refused. Skipping the module's checks silently would be worse.
- The contracts grow, because modules could not reach their own tables: a `ModuleContext` with the sender, the time and `IModuleTables`, and modules can add commands, queries and structure steps.
- `IModuleTables` works inside the engine's transaction. It refuses SQL that names a table of the engine or of another module, or that forgets `@business`. Module tables get the same row-level security.
- Module code runs on another thread for at most 2 seconds each time. After that, its tables are closed and the whole command is undone.
- Reactions run after the command's own work and before the commit. The engine writes the audit entry of module commands itself.
- Reports get a reader that only answers for the sites that were checked.
- A module's permission says which role has it at least.

## Tasks

### T1 Registration and switching
- [x] T1.1: A module for another engine version, or with a wrong or repeated name, stops the start-up with a clear message
- [x] T1.2: Two modules cannot add the same name, attribute or permission

### T2 Own tables
- [x] T2.1: A module reads and writes only its own tables, and only for one business
- [x] T2.2: A structure step without separation, or with a table of another name, is refused

### T3 Limits
- [x] T3.1: A module that fails, or takes over 2 seconds, cancels the whole command. Also when it ignores the cancellation
- [x] T3.2: A module report cannot read other sites and cannot write

### T4 The clothing sample
- [x] T4.1: It sells sizes and colours, and reports by size, without a change to an engine file
- [x] T4.2: Tests that every module must pass run on the sample
- [x] T4.3: A module that is switched off adds nothing: no commands, checks, labels, notes, permissions or reports
- [x] T4.4: Attributes with a definition are checked, and unknown ones are kept

## Acceptance criteria

- [x] AC-1: The clothing sample, with sizes and colours, sells and reports by size with **no change** to any `Engine.*` file
- [x] AC-2: A module that fails, or takes over 2 seconds, cancels the whole command
- [x] AC-3: Switching a module off hides it. Switching it on again shows its old data
- [x] AC-4: A module made for the wrong engine version stops start-up with a clear message
- [x] AC-5: A module report obeys permission and site limits, and cannot write data

## Result

Done on 2026-12-28. Proof, by acceptance criterion:

- AC-1: commit `5ab7860` adds the whole clothing sample and touches no `Engine.*` file. It sells and returns sizes and colours, counts them, and reports by size, on SQLite and PostgreSQL
- AC-2: a module that throws, waits, ignores the cancellation or blocks its thread costs one command after 2 seconds. Nothing of the sale is saved, no invoice number is lost, and a late write of the module fails
- AC-3: switched off, its commands, queries, checks, labels, notes and reports are gone. Switched on again, its old data is there
- AC-4: the message names the module, its version, and both engine versions
- AC-5: a module report is refused without permission, for other sites, when the report itself asks for more sites, and when it writes

Eight protections were also broken on purpose in separate copies. The tests noticed each one.

What the contracts gained: modules can now have own tables, commands and queries. Before this plan they could only check, react and report.

Decisions that the owner may want to change:

- A business that uses a module which the program does not have cannot work until the program is updated. Going on would silently skip that module's checks
- `ModuleRules` holds the tests that every module must pass. Plan 011 uses them for the restaurant

Not covered:

- The check of a module's SQL finds mistakes, not attacks. We write all modules ourselves (MOD-7)
- Changes in module tables are in the audit log, but not yet sent to the cloud (plan 014)
