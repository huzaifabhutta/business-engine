# 028 Encrypted tablet connections

Status: todo
Depends on: 020
Requirements: SEC-7
Needs from owner: none

## Problem

Tablets open the pages of the main computer without encryption. Whoever is in the same Wi-Fi and knows how can read PINs and orders. This must end before a paying shop uses tablets.

## What to build

- The way that was chosen in `docs/decisions/tablet-connections.md`: the shop has its own certificate authority, and each tablet installs it once
- A page that leads through this step, in English and Urdu

**Not in this plan:** trying it on real Android tablets and iPads (plan 025, before the first shop uses them).

## Acceptance criteria

- [ ] AC-1: After a tablet has the certificate, everything between it and the main computer is encrypted, without internet
- [ ] AC-2: The authority can only vouch for private addresses, and its key never leaves the main computer
- [ ] AC-3: Certificates renew themselves, also when the address of the computer changes, and tablets notice nothing
- [ ] AC-4: Without encryption, other devices only get the page that offers the certificate

## Result

_Not started._
