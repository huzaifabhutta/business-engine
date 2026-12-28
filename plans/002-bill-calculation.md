# 002 Bill calculation

Status: done
Depends on: 001
Requirements: CAL-1, CAL-2, CAL-3, CAL-4, CAL-5, CAL-6, CAL-7, CAL-8, CAL-9, CAL-11, DAT-1, TAX-10, PRF-3, QLT-4
Needs from owner: none

## Problem

A bill that is wrong by even one rupee, or uses a guessed tax rate, costs the owner money and trust, and can cause trouble with the tax authority.

## What to build

- `Money` and `Quantity` value types that cannot be mixed up or hold extra decimal places
- Tax rules with authority, category, payment kind, start date and who confirmed them
- Bill calculator: line and bill discounts, prices with or without tax, both discount bases, mixed tax categories

## Design

- `Amounts`: `Money` (2 decimal places) and `Quantity` (3). They refuse anything more precise, so no hidden fraction can exist. Rounding happens only through `Money.Round`.
- `Refusals`: `RefusedException` with a fixed code and a readable message. Throwing it cancels the whole command, so a refusal can never leave something half-done.
- `Taxes`: `TaxAuthority` holds an authority's own way of calculating. `TaxRuleBook` finds the rate for a category, payment kind and date, and never guesses. Both are data, so a new authority or rate needs no code.
- `Billing`: `BillCalculator` turns lines, a discount and a payment kind into a `Bill`.
- Which payment methods count as digital is decided outside the core, because it is a setting.
- Not built: storage of rates, screens, returns.

## Tasks

### T1 Money, quantity and refusals
- [x] T1.1: Too many decimal places, or an amount beyond the limit, is refused with a code
- [x] T1.2: Halves round away from zero, also below zero
- [x] T1.3: Money and quantity cannot be added or compared with each other

### T2 Tax rules
- [x] T2.1: The newest rule that has started is used. A rule for one payment kind goes before a general one from the same date
- [x] T2.2: A missing rate is refused, naming authority, category, payment kind and date
- [x] T2.3: An unconfirmed rate is refused in live mode and allowed in test mode
- [x] T2.4: Two rules for the same case and date are refused

### T3 Bill calculator
- [x] T3.1: All examples in specification 5.3 are exact
- [x] T3.2: Mixed categories and mixed price types work on one bill
- [x] T3.3: An empty bill, a quantity of zero or less, a negative amount and a discount larger than its base are refused
- [x] T3.4: Tax-inclusive price with tax before discount is refused

### T4 Proof
- [x] T4.1: 100,000 random bills add up, with no line below zero
- [x] T4.2: Same result and same messages in English, Urdu and German settings
- [x] T4.3: 100 lines take less than 5 ms
- [x] T4.4: `./check.sh --full` fails below 95% branch coverage of `Engine.Core`

## Acceptance criteria

- [x] AC-1: Every example in specification 5.3 gives exactly the stated figures
- [x] AC-2: 100,000 random bills always add up, and no line goes below zero
- [x] AC-3: A missing rate refuses the bill and names the authority, category, payment kind and date
- [x] AC-4: Tax-inclusive price with tax before discount is refused
- [x] AC-5: Results are the same under English, Urdu and German language settings
- [x] AC-6: An unconfirmed rate is refused in live mode and allowed in test mode
- [x] AC-7: A 100-line bill is calculated within 5 ms on this Mac
- [x] AC-8: At least 95% of code branches in `Engine.Core` are covered

## Result

Closed on 28 December 2026. All criteria are proven by tests that run on every commit, except the coverage limit, which runs in `./check.sh --full`.

- AC-1, AC-3, AC-4: `BillCalculatorTests` and `TaxRuleBookTests`.
- AC-2: `Random_bills_always_add_up`, 100,000 new random bills on each run.
- AC-5: `The_language_of_the_computer_changes_nothing`.
- AC-6: `Live_sales_need_a_confirmed_rate`. No real rate is in the code yet, and none is confirmed.
- AC-7: `A_bill_of_100_lines_takes_less_than_5_milliseconds`. Measured on this Mac, not on a shop computer (plan 022).
- AC-8: 100% of branches. The limit was tried with untested code and refused it at 81.8%.
