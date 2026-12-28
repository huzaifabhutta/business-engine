# 001 Solution foundation

Status: todo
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

## Acceptance criteria

- [ ] AC-1: `./check.sh` succeeds on a clean copy with 0 warnings
- [ ] AC-2: The build fails when a warning is added on purpose, and passes again when it is removed
- [ ] AC-3: An architecture test fails when `Engine.Core` refers to a module, uses the clock, or contains the word *kitchen*. Each case is tried once
- [ ] AC-4: The contracts in specification section 10.4 are in `Engine.Contracts` and compile
- [ ] AC-5: A report lists every *Must* requirement that has no test naming its ID yet

## Result

_Not started._
