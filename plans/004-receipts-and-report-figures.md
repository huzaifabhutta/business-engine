# 004 Receipt content and report figures

Status: doing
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

## Design

- New library `Engine.Runtime`: carries out commands, builds receipts and runs reports. It uses `Engine.Core` for the rules and `Engine.Contracts` for what the outside sees. The specification named no place for this. `Engine.Storage` will depend on it, never the other way round.
- `FinishedDocument` is a completed sale or credit note with everything a receipt or report ever needs, including names, rates and labels of that day. It cannot exist with payments that do not match, so an unpaid order can never get a receipt.
- `ReceiptBuilder` turns a finished document, its tax status, notes and copy details into a `Receipt`.
- `LabelBook` finds the word for an engine name: first in the language, then in English, then the name itself.
- The four reports use the same `IReport` and `IReportReader` as modules will. For that, `SaleRecord` also gets payments, discount, tax rate and operator.
- Not built: storage, reprint counting (plan 006), closing, exceptions and stock reports (plan 009).

## Tasks

### T1 Finished documents
- [x] T1.1: A document whose payments do not equal its total, or without lines, is refused
- [x] T1.2: As a report record, a credit note has negative amounts
- [x] T1.3: Every refusal in the engine has a code in one fixed style

### T2 Labels
- [ ] T2.1: A module's label replaces the engine's. A missing one falls back to English, then to the engine's name
- [ ] T2.2: Urdu labels are returned unchanged
- [ ] T2.3: Every receipt word has an English and an Urdu label

### T3 Receipts
- [ ] T3.1: A receipt depends only on the finished document, its tax result, notes and copy details
- [ ] T3.2: The five tax statuses have five different texts
- [ ] T3.3: The second copy is a duplicate, and test mode is visible

### T4 Reports
- [ ] T4.1: Sales, items, payments and tax reports have typed columns, and each row fits them
- [ ] T4.2: They agree exactly over 100,000 random sales and returns
- [ ] T4.3: Days are business dates

## Acceptance criteria

- [ ] AC-1: A receipt is unchanged after its item is renamed and repriced
- [ ] AC-2: An unpaid or cancelled order has no receipt
- [ ] AC-3: Each of the five tax statuses is clearly different on the receipt
- [ ] AC-4: Module notes appear, but cannot change lines or totals
- [ ] AC-5: The four reports agree exactly over 100,000 random sales and returns
- [ ] AC-6: A missing label falls back to the engine's name. An Urdu label is returned correctly

## Result

_Not started._
