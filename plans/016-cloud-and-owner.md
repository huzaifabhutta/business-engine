# 016 Cloud and owner's reports

Status: todo
Depends on: 015
Requirements: SEC-4, SEC-12, DAT-5, DAT-11, RCP-6, RPT-5, PRF-7, PRF-8
Needs from owner: none

## Problem

Owners with several branches want one clear answer each night without phoning every manager.

## What to build

- Cloud program with owner sign-in using a second step
- Owner's nightly report across sites, in a phone-sized page
- Menu, price and staff management
- Support access only with the owner's permission

**Not in this plan:** sending by WhatsApp, which needs an account and message fees to be agreed first.

## Acceptance criteria

- [ ] AC-1: Every API call is tried with another business's ID, and every one fails
- [ ] AC-2: The nightly report shows sales, money received, shortages and exceptions by site, and marks unsynced sites as incomplete
- [ ] AC-3: A receipt sent by the cloud is marked Duplicate
- [ ] AC-4: The report for 10 sites opens within 2 seconds. The cloud receives 500 events a second for 5 minutes
- [ ] AC-5: Support cannot open a business without permission, and each visit is recorded
- [ ] AC-6: No automatic process deletes sales younger than 6 years

## Result

_Not started._
