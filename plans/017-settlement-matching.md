# 017 Matching card and wallet money

Status: todo
Depends on: 016
Requirements: CAL-12
Needs from owner: none

## Problem

Card, Raast and wallet payments can go missing for days, and nobody notices because cash is all that gets counted.

## What to build

- Import of settlements from a file or by hand
- Matching by reference, then amount and date, with known fees
- Unmatched money report

**Not in this plan:** direct bank connections. Real statement files are needed later to add each bank's format.

## Acceptance criteria

- [ ] AC-1: Matched, waiting, missing and unknown are each shown correctly in a prepared example
- [ ] AC-2: Two equally possible matches are left for a person to decide
- [ ] AC-3: Importing the same file twice changes nothing
- [ ] AC-4: A wrong match can be undone, and both actions are recorded

## Result

_Not started._
