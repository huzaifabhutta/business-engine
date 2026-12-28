# 012 Restaurant: kitchen tickets

Status: todo
Depends on: 011
Requirements: RCP-10, RCP-11
Needs from owner: none

## Problem

Kitchens cook the wrong thing, or miss a change, when orders are shouted or handwritten.

## What to build

- Tickets sent to a kitchen, bar or other named place, by menu group
- Added and cancelled items sent as separate tickets
- Kitchen screen in the browser

## Acceptance criteria

- [ ] AC-1: Sending an order twice never cooks it twice. Only new items are sent
- [ ] AC-2: Cancelling a sent item needs a reason and permission, and the kitchen sees it
- [ ] AC-3: One order for the kitchen and bar makes one ticket for each
- [ ] AC-4: Tickets wait while the printer is off and survive a restart. A possible repeat is marked Reprint
- [ ] AC-5: The kitchen screen shows a new order within 1 second

## Result

_Not started._
