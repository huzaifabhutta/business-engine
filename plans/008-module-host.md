# 008 Module system

Status: todo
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

## Acceptance criteria

- [ ] AC-1: The clothing sample, with sizes and colours, sells and reports by size with **no change** to any `Engine.*` file
- [ ] AC-2: A module that fails, or takes over 2 seconds, cancels the whole command
- [ ] AC-3: Switching a module off hides it. Switching it on again shows its old data
- [ ] AC-4: A module made for the wrong engine version stops start-up with a clear message
- [ ] AC-5: A module report obeys permission and site limits, and cannot write data

## Result

_Not started._
