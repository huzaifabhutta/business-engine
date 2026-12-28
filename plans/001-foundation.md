# 001 Solution foundation

Status: done
Depends on: none
Requirements: PLT-1, PLT-2, ARC-1, ARC-2, ARC-3, ARC-4, ARC-6, ARC-7, SEC-11, QLT-2, QLT-3, QLT-5, QLT-6
Needs from owner: none

## Problem

Without fixed boundaries from the first day, business-specific code leaks into the engine and every new business type becomes harder to add.

## What to build

- Solution with `Engine.Core`, `Engine.Contracts` and test projects, laid out as in specification section 3
- Shared build settings, `.editorconfig` and one file for package versions
- Architecture tests for library references, forbidden domain words and forbidden APIs in the core
- `check.sh`: one command that builds, checks formatting, runs all tests and checks packages for known security problems

**Not in this plan:** automatic builds on a server (plan 024).

## Design

- `Directory.Build.props`, `Directory.Packages.props` and `.editorconfig` hold every shared setting, so a new project gets them automatically.
- `Engine.Contracts` holds one public type per file, in folders by subject. `Engine.Core` starts empty and gets its first types in plan 002.
- `Architecture.Tests` reads the compiled files, not the source, so a rule cannot be avoided by writing the code differently. It picks up every `Engine.*` and `Modules.*` project by itself.
- Two deliberately broken sample projects prove, on every run, that each rule catches what it should.
- Not built: anything that needs a database, a server for automatic builds, or a package for architecture tests, because .NET can read its own files.

## Tasks

### T1 Solution and shared settings
- [x] T1.1: The solution builds on .NET 10 with 0 warnings
- [x] T1.2: A warning added on purpose breaks the build
- [x] T1.3: Tests check that all projects target .NET 10, package versions are exact and in one file, and the security check of packages is on

### T2 Contracts
- [x] T2.1: Every type in specification section 10.4 exists, with one type per file and a comment on each
- [x] T2.2: A missing comment on a public contract breaks the build

### T3 Architecture rules
- [x] T3.1: The broken samples are caught for: module reference, clock, random ID, file access, `double`, and a domain word in a name and in a text
- [x] T3.2: All real `Engine.*` projects pass, and a new one is included without editing the tests
- [x] T3.3: No test source contains the address of a real tax authority

### T4 One command for all checks
- [x] T4.1: `./check.sh` builds, checks formatting and runs the tests. `--full` adds the slow ones
- [x] T4.2: It fails when formatting is wrong or a test fails
- [x] T4.3: Unit tests finish within 30 seconds

## Acceptance criteria

- [x] AC-1: `./check.sh` succeeds on a clean copy with 0 warnings
- [x] AC-2: The build fails when a warning is added on purpose, and passes again when it is removed
- [x] AC-3: An architecture test fails when `Engine.Core` refers to a module, uses the clock, or contains the word *kitchen*. Each case is tried once
- [x] AC-4: The contracts in specification section 10.4 are in `Engine.Contracts` and compile
- [x] AC-5: A report lists every *Must* requirement that has no test naming its ID yet

## Result

Closed on 28 December 2026.

- AC-1: `git clone` into an empty folder, then `./check.sh`: 0 warnings, 0 errors, 27 tests passed.
- AC-2: an unused variable gave `CS0168` as an error. Removing it built again.
- AC-3: kept permanently as two broken sample projects. `Broken_sample_is_caught_by_every_rule` proves each case on every run.
- AC-4: `Every_contract_in_the_specification_exists` compares the specification with the code.
- AC-5: `python3 plans/plan.py coverage` lists them.

Changes to the documents: `IEventHandler` is now `IEventReaction`, and modules are named `Modules.*`, because .NET reserves the old names. The newer .NET test runner is used, so three test packages were not needed.
