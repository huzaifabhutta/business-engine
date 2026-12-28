# 015 Settings from cloud to site

Status: todo
Depends on: 014
Requirements: SYN-7, OPS-6
Needs from owner: none

## Problem

Prices and staff must be managed in one place, and must never be half-updated at a branch.

## What to build

- Numbered settings versions, downloaded and applied as one unit
- Support for older event versions

## Acceptance criteria

- [ ] AC-1: A price changed in the cloud reaches the site, and old bills do not change
- [ ] AC-2: A download cut off at any point leaves the old settings working
- [ ] AC-3: An open order follows a written rule when a price changes: it keeps the price from when the item was added
- [ ] AC-4: Events saved from every earlier version are still accepted by the current cloud

## Result

_Not started._
