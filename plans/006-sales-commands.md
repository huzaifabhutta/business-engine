# 006 Sales, payments and corrections

Status: doing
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

## Design

- One handler for each command in `Engine.Runtime`, in folders by subject: `Settings`, `Items`, `Sales`, `Orders`, `Returns`, `Cash`, `Stock`, `Customers`, `Receipts`, `Tickets`, `Audit`. New tables come in structure step 2.
- Settings of a site are saved as numbered versions that never change. Plan 015 will download them. Staff and stations have only names here, and plan 007 adds rights and approval.
- Handlers write their own audit entries, because an automatic copy of a command could contain a PIN. The command engine refuses to save a command that wrote none.
- An entry's fingerprint covers its content and the fingerprint before it. The last number is also kept in the counters, so a missing last entry is noticed.
- The business date is the later of the clock's date and the day after the last closing. So a return after closing lands on the new day. The database itself also refuses entries on a closed day.
- Cash goes to the drawer of the device, or to the person who holds the goods of a delivered order. Closing needs a count for every holder of cash.
- One order becomes one sale with the same lines. An order has a version number, so two people cannot overwrite each other.
- Not built: rights (plan 007), module checks and notes (plan 008), the tax number itself (plan 018).

## Tasks

### T1 Settings, items and audit
- [x] T1.1: Settings are saved as versions, and wrong ones are refused
- [x] T1.2: Items are saved by a command. A used code is refused
- [x] T1.3: Every command leaves an audit entry, or is not saved
- [x] T1.4: A changed, removed or added audit entry is found, also the last one

### T2 Sale
- [x] T2.1: A sale saves its document, payments, stock and cash together, with the right tax and the next invoice number of its station
- [x] T2.2: Payments that differ from the total are refused, and nothing is saved
- [x] T2.3: A sale on credit needs a customer and raises their balance

### T3 Orders
- [x] T3.1: An order can be placed, changed, moved through its steps and cancelled. Wrong steps are refused
- [x] T3.2: A change based on an old version is refused
- [x] T3.3: Advance payments count once in the cash and are part of the sale's payments

### T4 Returns
- [ ] T4.1: A return makes a credit note with its own number, and gives back money and stock
- [ ] T4.2: All parts of a sale returned one by one give back exactly its total. More is refused

### T5 Cash and closing
- [ ] T5.1: Cash in, cash out, customer payments and stock changes are recorded with a reason
- [ ] T5.2: Closing gives the difference for each cash holder, and needs a count for each
- [ ] T5.3: A closed day accepts nothing more, also by direct SQL

### T6 Receipts and tickets
- [ ] T6.1: Copies are numbered, and every copy after the first is a duplicate
- [ ] T6.2: Tickets wait in a queue after a restart, and disappear if their command fails

### T7 The whole day
- [ ] T7.1: A full day with every payment method ends with the right closing and reports that agree
- [ ] T7.2: Every command in the contracts has a handler
- [ ] T7.3: 95% of sales take less than 200 ms with 2 years of data

## Acceptance criteria

- [ ] AC-1: A full day works from opening float to closing: sales in every payment method, a return and an expense, with a correct result
- [ ] AC-2: Payments that do not equal the total are refused
- [ ] AC-3: The second copy of a receipt is marked Duplicate, and both copies are in the audit log
- [ ] AC-4: Changing or removing any audit entry is found by the checking tool
- [ ] AC-5: A closed day refuses new entries. A later return is recorded on the new day
- [ ] AC-6: 95% of sales complete within 200 ms on this Mac, with 2 years of data

## Result

_Not started._
