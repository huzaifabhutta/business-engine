# 013 Restaurant: payment and closing

Status: doing
Depends on: 012
Requirements: CAL-12, RCP-4, RPT-7
Needs from owner: none

## Problem

The owner's main question every night, *is any money missing?*, must be answered in a few minutes by a tired cashier.

## What to build

- Payment screen with totals for cash and digital, split payments and split bills
- Receipt on screen, opening float, cash in and out, counting and closing
- Reports by table, waiter and dish
- Sample restaurant with realistic data for demonstrations

## Design

- The engine answers what a sale would cost in cash and digitally, with the code that completes sales. Screens never work out tax.
- **Equal shares** are one invoice with several payments, so they always add up. **By items** makes a second order with `SplitOrder`, so everyone gets their own invoice and the tax rate of their own way of paying.
- `SplitOrder` keeps the prices of the order. It refuses to divide a line if rounding would change the total by a paisa. Nothing is cooked again.
- New queries for every business: `PriceSale`, `PriceReturn`, `ListSales` (to find a bill again) and `ReadOpenDay` (who still has to count, without any amount).
- The day is closed in the engine as before. The screen gets the expected cash only as the answer to the counted cash.
- Reports by table, waiter and dish belong to the module. It remembers the table and the waiter of each paid order. A new kind of column, `Person`, holds the ID of a member of staff.
- Receipts are shown in the browser and can be printed from there. The receipt printer belongs to plan 020.
- The demonstration is `App.Site --demo`. It plays two weeks of an invented restaurant through the engine's own commands, in its own folder and in test mode.
- Not built: rounding cash to whole rupees (needs a tax adviser), tips, matching of card settlements.

## Tasks

### T1 Paying and splitting in the engine
- [x] T1.1: What a sale costs in cash and digitally is known before it is paid, and is exactly what is charged
- [x] T1.2: An order can be split by items, and both parts add up exactly to the original

### T2 Finding, returning and counting in the engine
- [x] T2.1: Bills of a day can be found again, with what was returned already, and a return has a price before it is made
- [x] T2.2: Everyone who still has to count their cash is listed without an amount

### T3 Restaurant module
- [x] T3.1: Splitting an order cooks nothing again and cancels nothing
- [x] T3.2: Receipts show the table, and reports by table, waiter and dish agree with the engine's reports

### T4 Paying on the screen
- [x] T4.1: Both totals are shown first. Cash with change, one digital payment, and shares are paid
- [x] T4.2: Guests pay for their own items, and each gets a receipt

### T5 Bills, cash and reports on the screen
- [ ] T5.1: A bill is found, printed again and returned
- [ ] T5.2: Cash is moved, counted and closed without seeing the expected amount first
- [ ] T5.3: Reports are shown for a day or a period

### T6 Demonstration
- [ ] T6.1: One command starts an invented restaurant with two weeks of sales
- [ ] T6.2: A full evening is played in the browser, and all reports agree

## Acceptance criteria

- [ ] AC-1: The cash total and the digital total are both shown before the payment kind is chosen
- [ ] AC-2: A bill split by items or equally adds up exactly to the original
- [ ] AC-3: Counted cash is entered before the expected amount is shown
- [ ] AC-4: A full evening is played through the browser: 20 orders, a cancellation, a return, a reprint and the closing. All reports agree
- [ ] AC-5: The owner can start the demonstration on this Mac with one command from the README

## Result

_Not started._
