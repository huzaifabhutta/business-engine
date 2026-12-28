# 006 Sales, payments and corrections

Status: todo
Depends on: 005
Requirements: RCP-4, RCP-5, RCP-10, SEC-9, PRF-1, PRF-10
Needs from owner: none

## Problem

Calculations and storage are not useful until staff can actually sell, return goods, move cash and close the day.

## What to build

- Commands: place and change an order, complete a sale, return, cash in and out, close the day
- Stock movements and customer credit
- Receipt copies with numbers, and the ticket queue
- Audit log where each entry carries a fingerprint of the one before

## Acceptance criteria

- [ ] AC-1: A full day works from opening float to closing: sales in every payment method, a return and an expense, with a correct result
- [ ] AC-2: Payments that do not equal the total are refused
- [ ] AC-3: The second copy of a receipt is marked Duplicate, and both copies are in the audit log
- [ ] AC-4: Changing or removing any audit entry is found by the checking tool
- [ ] AC-5: A closed day refuses new entries. A later return is recorded on the new day
- [ ] AC-6: 95% of sales complete within 200 ms on this Mac, with 2 years of data

## Result

_Not started._
