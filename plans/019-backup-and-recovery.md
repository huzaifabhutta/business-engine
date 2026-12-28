# 019 Backup, recovery and health

Status: todo
Depends on: 016
Requirements: REL-2, REL-3, REL-4, REL-6, SYN-10, OPS-3
Needs from owner: none

## Problem

Branch computers fail. A restaurant that loses its records, or cannot sell for a day, will not stay a customer.

## What to build

- Encrypted nightly backups, and restore
- Replacing a site computer from the cloud
- Damage check at start-up, health warnings and a support view

## Acceptance criteria

- [ ] AC-1: A backup is made while sales continue, and restores to identical totals
- [ ] AC-2: Restoring an old backup never reuses an invoice or event number
- [ ] AC-3: A replacement node continues selling, the old one is refused, and its unsent sales can be recovered
- [ ] AC-4: A damaged database stops selling and shows clear recovery steps
- [ ] AC-5: Warnings appear for low disk space and 24 hours without sync

## Result

_Not started._
