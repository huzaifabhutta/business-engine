# 009 Standard reports

Status: todo
Depends on: 008
Requirements: RPT-1, RPT-4, RPT-10, PRF-4, PRF-9
Needs from owner: none

## Problem

Owners need figures they can trust and check against each other, without a slow report holding up the counter.

## What to build

- The site reports in specification 7.1: closing, sales, items, payments, tax, exceptions and stock
- Report list that combines engine and module reports

**Not in this plan:** the unmatched money report (plan 017).

## Acceptance criteria

- [ ] AC-1: Each report gives the same figures on SQLite and PostgreSQL
- [ ] AC-2: Figures for a closed day are the same before and after a later return
- [ ] AC-3: The exceptions report shows discounts, returns, cancellations and duplicates by operator
- [ ] AC-4: Sales stay within 200 ms while a 30-day report runs
- [ ] AC-5: A closing with 2,000 sales takes under 3 seconds, and a report on 60,000 sales under 5 seconds

## Result

_Not started._
