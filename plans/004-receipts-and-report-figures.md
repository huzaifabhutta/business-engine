# 004 Receipt content and report figures

Status: todo
Depends on: 003
Requirements: RCP-1, RCP-2, RCP-3, RCP-7, RCP-9, RPT-2, RPT-3, RPT-9, DAT-8, MOD-4, CMD-6
Needs from owner: none

## Problem

If each screen or printer works out its own receipt and totals, they will disagree, and nobody knows which one is right.

## What to build

- Receipt builder that uses only what was saved with the sale
- Report calculations for sales, items, payments and tax, returned as typed columns and rows
- Label lookup by engine name and language
- Errors with a fixed code and a readable message

## Acceptance criteria

- [ ] AC-1: A receipt is unchanged after its item is renamed and repriced
- [ ] AC-2: An unpaid or cancelled order has no receipt
- [ ] AC-3: Each of the five tax statuses is clearly different on the receipt
- [ ] AC-4: Module notes appear, but cannot change lines or totals
- [ ] AC-5: The four reports agree exactly over 100,000 random sales and returns
- [ ] AC-6: A missing label falls back to the engine's name. An Urdu label is returned correctly

## Result

_Not started._
