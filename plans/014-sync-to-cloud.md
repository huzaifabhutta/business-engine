# 014 Sync from site to cloud

Status: todo
Depends on: 013
Requirements: SYN-1, SYN-2, SYN-3, SYN-4, SYN-5, SYN-6, SYN-8, SYN-9
Needs from owner: none

## Problem

The owner needs figures from every branch, while each branch must keep selling when the internet fails.

## What to build

- The audit log goes to the cloud too. It holds the command ID, which links a command across screen, site and cloud (OPS-2)
- Event sending in order, in compressed batches, with retries
- Cloud receiver that ignores repeats and asks for gaps
- Daily comparison of counts and totals

## Acceptance criteria

- [ ] AC-1: A site sells for 7 simulated days offline, then syncs. Totals are identical
- [ ] AC-2: 30 simulated days offline do not stop or slow selling
- [ ] AC-3: Every batch sent twice and in mixed order changes no totals
- [ ] AC-4: The connection is cut at 200 random moments. Nothing is lost or doubled
- [ ] AC-5: 7 days of 2,000 sales each are sent within 10 minutes at a simulated 2 Mbps
- [ ] AC-6: A record removed from the cloud copy on purpose is found by the daily comparison
- [ ] AC-7: The last successful sync is visible on screen

## Result

_Not started._
