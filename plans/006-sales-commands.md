# 006 Sales, payments and corrections

Status: done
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
- [x] T4.1: A return makes a credit note with its own number, and gives back money and stock
- [x] T4.2: All parts of a sale returned one by one give back exactly its total. More is refused

### T5 Cash and closing
- [x] T5.1: Cash in, cash out, customer payments and stock changes are recorded with a reason
- [x] T5.2: Closing gives the difference for each cash holder, and needs a count for each
- [x] T5.3: A closed day accepts nothing more, also by direct SQL

### T6 Receipts and tickets
- [x] T6.1: Copies are numbered, and every copy after the first is a duplicate
- [x] T6.2: Tickets wait in a queue after a restart, and disappear if their command fails

### T7 The whole day
- [x] T7.1: A full day with every payment method ends with the right closing and reports that agree
- [x] T7.2: Every command in the contracts has a handler
- [x] T7.3: 95% of sales take less than 200 ms with 2 years of data

## Acceptance criteria

- [x] AC-1: A full day works from opening float to closing: sales in every payment method, a return and an expense, with a correct result
- [x] AC-2: Payments that do not equal the total are refused
- [x] AC-3: The second copy of a receipt is marked Duplicate, and both copies are in the audit log
- [x] AC-4: Changing or removing any audit entry is found by the checking tool
- [x] AC-5: A closed day refuses new entries. A later return is recorded on the new day
- [x] AC-6: 95% of sales complete within 200 ms on this Mac, with 2 years of data

## Result

Done on 2026-12-28. Proof, by acceptance criterion, on SQLite and PostgreSQL:

- AC-1: a day with an opening float, a sale in each of the 7 payment methods, an order with an advance, a return, an expense and a customer payment. The closing matches a calculation by hand (9,571.60 expected), and four reports agree on 16,839.60
- AC-2: refused when 1 paisa too low or too high. Nothing is saved, and no invoice number is lost
- AC-3: the second copy is a duplicate, and both copies are in the audit log with who, when and medium
- AC-4: 28 ways to change or remove an entry on each database, also the first and the last, are all found
- AC-5: a return after the closing lands on the next day. The database itself also refuses entries on a closed day
- AC-6: 95% of sales took 2.4 ms or less with 109,500 earlier sales (limit 200 ms), and receipts 0.7 ms (limit 50 ms). This Mac is faster than a shop's PC, so plan 022 measures it again

Decisions that the owner may want to change:

- Bank transfers and cheques get the cash tax rate until a tax adviser confirms more
- A sale of an order must have exactly the lines of the order. A bill is split by splitting the order first
- Phone numbers stay out of the audit log, because nothing can be removed from it

Not covered: someone who rewrites the whole database can also rewrite the whole audit chain. That is only found by comparing it with the cloud's copy (plan 014).
