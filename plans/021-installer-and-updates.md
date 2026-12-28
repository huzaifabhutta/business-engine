# 021 Installer and updates

Status: todo
Depends on: 020
Requirements: OPS-4, OPS-5, OPS-7
Needs from owner: none

## Problem

With hundreds of customers, nobody can visit each shop to install or update the program.

## What to build

- Installer, signed updates and automatic return to the old version
- Gradual release to a few sites first

**Not in this plan:** buying the signing certificate. A test certificate is used until then.

## Acceptance criteria

- [ ] AC-1: Update logic is tested: outside business hours, with a backup first
- [ ] AC-2: An unsigned or changed update is refused
- [ ] AC-3: An update that fails to start returns to the old version with data intact
- [ ] AC-4: A new version can be limited to chosen sites

## Result

_Not started._
