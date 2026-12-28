# 007 Staff, devices and permissions

Status: todo
Depends on: 006
Requirements: SEC-1, SEC-2, SEC-3, SEC-5
Needs from owner: none

## Problem

If anyone can give discounts, refunds or see all reports, the engine cannot protect the owner's money.

## What to build

- Users, roles and permissions, checked inside the engine
- Device approval and blocking
- PIN sign-in that works offline

**Not in this plan:** owner sign-in to the cloud (plan 016).

## Acceptance criteria

- [ ] AC-1: Every row of the table in specification section 11 is tested for operator, manager and owner
- [ ] AC-2: A test lists all commands and queries, and fails if one has no permission check
- [ ] AC-3: Five wrong PINs lock sign-in for 5 minutes, also after a restart
- [ ] AC-4: A blocked device is refused
- [ ] AC-5: The database contains no readable PIN or password

## Result

_Not started._
