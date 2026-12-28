# 009 Standard reports

Status: done
Depends on: 008
Requirements: RPT-1, RPT-4, RPT-10, PRF-4, PRF-9
Needs from owner: none

## Problem

Owners need figures they can trust and check against each other, without a slow report holding up the counter.

## What to build

- The site reports in specification 7.1: closing, sales, items, payments, tax, exceptions and stock
- Report list that combines engine and module reports

**Not in this plan:** the unmatched money report (plan 017).

## Design

- What an owner should notice gets a table of its own, `exception_entries`, written in the same transaction: discounts, prices below the item's price, returns, cancelled orders and duplicate receipts. Each has its own event for the cloud. A lower price was recorded nowhere before.
- `IReportReader` gets three more questions, for closings, stock and exceptions. Modules can use them too, with the same limits on sites.
- The expected cash in the report comes from the same rule as the closing itself.
- The tax report shows how much was sold without a tax number so far. Only this column may change for a closed day.
- `ListReports` gives the reports of the engine and of the active modules that the person may run.
- Reports read from a snapshot, so they neither block sales nor wait for them. A speed test measures both together.

## Tasks

### T1 Exceptions
- [x] T1.1: Each exception is saved with its sale, return, order or receipt, or not at all
- [x] T1.2: The report shows them by operator, with number and amount

### T2 Closing, stock and tax
- [x] T2.1: The closing report equals the closing, also for a day that is still open
- [x] T2.2: The stock report shows quantity before, in, out and now
- [x] T2.3: The tax report shows sales without a tax number
- [x] T2.4: All reports give the same figures on both databases, and a closed day stays the same after a later return

### T3 List
- [x] T3.1: The list has the reports of the engine and of the modules, but only what the person may run

### T4 Speed
- [x] T4.1: Sales stay fast during a 30-day report. The closing and the report meet their limits

## Acceptance criteria

- [x] AC-1: Each report gives the same figures on SQLite and PostgreSQL
- [x] AC-2: Figures for a closed day are the same before and after a later return
- [x] AC-3: The exceptions report shows discounts, returns, cancellations and duplicates by operator
- [x] AC-4: Sales stay within 200 ms while a 30-day report runs
- [x] AC-5: A closing with 2,000 sales takes under 3 seconds, and a report on 60,000 sales under 5 seconds

## Result

All seven site reports work, and give the figures calculated by hand on both databases.

- **Exceptions:** discounts, lower prices, returns, cancellations and duplicate receipts are saved with the thing itself, and each has its own event, so the cloud will learn about them.
- **Closed day:** the same after a later return. Only the amount without a tax number can still change.
- **Speed on this Mac, SQLite:** closing a day with 2,000 sales 0.03 s. With 60,000 sales, sales by item 1.4 s and every other report under 1.1 s. While reports ran without a break, 95% of sales took under 4 ms.
- **Protections:** eight were broken on purpose in a copy, and tests noticed each one.

**Limits:** the speed was not measured on a small Windows PC (plan 022). The speed test has no old exceptions, so that report was measured almost empty. Cancelling a failed delivery and returning its sale show as two exceptions, because they are two actions.
