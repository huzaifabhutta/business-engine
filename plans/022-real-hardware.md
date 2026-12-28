# 022 Test on real Windows hardware

Status: waiting
Depends on: 021
Requirements: PLT-5, PLT-6, RCP-8, SEC-8, REL-1, REL-5, PRF-1, PRF-2, PRF-3, PRF-4, PRF-5, PRF-6, PRF-9
Needs from owner: A basic Windows PC and an 80 mm receipt printer with a cash drawer

## Problem

Everything so far was tested on a fast Mac. A low-cost shop computer and a real printer behave differently.

## What to build

- Test script that a person can follow on the PC, with results saved to a file
- Fixes for whatever the tests find

## Acceptance criteria

- [ ] AC-1: The app installs and sells on the PC with nothing else installed first
- [ ] AC-2: Receipts, kitchen tickets, QR code, Urdu and the cash drawer work on the real printer
- [ ] AC-3: All speed targets are measured with 2 years of data. Any missed target is fixed, or changed with the owner's agreement
- [ ] AC-4: The power is really cut during sales at least 10 times, with no confirmed sale lost
- [ ] AC-5: A replacement PC is selling within 60 minutes

## Result

_Not started._
