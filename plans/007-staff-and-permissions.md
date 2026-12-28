# 007 Staff, devices and permissions

Status: doing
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

## Design

- Three roles: operator, manager and owner. Each has a fixed set of permission names. Modules add their own in plan 008.
- Every command and query handler must name its permission, or it does not compile. The engine checks it before the handler runs, together with the device and the person. The few that need no signed-in person use a different base class, and a test lists them.
- The engine reads the settings, time, device and person once, and gives them to the handler.
- A new site is set up by one command, which works only once: settings, the owner's PIN and the first device.
- Devices ask for approval, and a manager approves or blocks them. Only a device with a station code can take payments. Stations move from the settings to the devices.
- PINs are kept as PBKDF2 hashes with 600,000 rounds. A secret has its own type that shows only `***` when written, so it cannot reach the logs, the audit or the stored commands.
- A wrong PIN is an answer and not a refusal, because a refusal would also undo the counting. 5 wrong PINs lock the device and the person for 5 minutes.
- Queries read without waiting for commands, and cannot write.
- A price below the item's price counts as a discount. Otherwise the discount limit could be avoided.

## Tasks

### T1 Permissions
- [x] T1.1: Every command names a permission, and a person without it is refused
- [x] T1.2: Commands without a signed-in person are listed in a test
- [x] T1.3: A site can be set up only once, by its owner

### T2 Devices
- [x] T2.1: A new device can do nothing until a manager approves it
- [x] T2.2: A blocked device is refused at once
- [x] T2.3: A device without a station code cannot take payments

### T3 Sign-in
- [x] T3.1: The right PIN signs in without internet. 5 wrong PINs lock for 5 minutes, also after a restart
- [x] T3.2: No PIN, device key or sign-in code can be found in the database

### T4 Queries and reports
- [x] T4.1: Queries check permissions like commands, and cannot write
- [x] T4.2: Operators see their own closing, managers their own site, and owners all sites

### T5 The table of the specification
- [x] T5.1: Every row is tried by every role

## Acceptance criteria

- [ ] AC-1: Every row of the table in specification section 11 is tested for operator, manager and owner
- [ ] AC-2: A test lists all commands and queries, and fails if one has no permission check
- [ ] AC-3: Five wrong PINs lock sign-in for 5 minutes, also after a restart
- [ ] AC-4: A blocked device is refused
- [ ] AC-5: The database contains no readable PIN or password

## Result

_Not started._
