# 018 Tax queue and Punjab connector

Status: todo
Depends on: 013
Requirements: TAX-1, TAX-2, TAX-3, TAX-4, TAX-5, TAX-6, TAX-7, TAX-8, TAX-9, RCP-7
Needs from owner: none

## Problem

Each sale may need a tax number from PRA, but a slow or broken tax service must not stop the queue at the counter or create duplicate invoices.

## What to build

- Submission queue in the database
- Punjab connector written from PRA's published document, and a simulated PRA service for tests
- Manager's list of pending, rejected and uncertain invoices

**Not in this plan:** proof against PRA's own software (plan 023).

## Acceptance criteria

- [ ] AC-1: Accepted, refused, slow, no answer and service-off are each tested against the simulator with the right status
- [ ] AC-2: No answer after sending gives *Uncertain*, and it is not resent automatically
- [ ] AC-3: The operator never waits more than 5 seconds
- [ ] AC-4: Queued invoices survive a restart and are sent in order
- [ ] AC-5: A return waits until its sale has a tax number
- [ ] AC-6: Test-mode receipts are clearly marked, and test and live settings cannot be mixed
- [ ] AC-7: `Engine.Core` is not changed
- [ ] AC-8: No test contacts a real tax address

## Result

_Not started._
