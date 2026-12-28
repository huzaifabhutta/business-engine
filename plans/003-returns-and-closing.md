# 003 Returns and daily closing

Status: done
Depends on: 002
Requirements: CAL-10, CAL-12, DAT-4
Needs from owner: none

## Problem

Owners cannot tell each night whether money is missing, and returns are the easiest place to hide it.

## What to build

- Credit note calculation from the original sale
- Business date from time and the site's day-start hour
- Expected cash and difference for each cash holder

**Not in this plan:** matching card and wallet settlements (plan 017).

## Design

- `Returns`: `ReturnCalculator` works out what to give back from the original line, what was returned before and what is returned now. Each amount is the difference between two running totals, so the parts always add up to the original, in any order.
- `Closing`: `BusinessDay` turns a time into a business date. `CashClosing` compares expected with counted cash for one cash holder. A till, a person and a company are all just holders.
- Amounts of a return are positive here. The storage and report parts decide how to show them.
- Not built: matching of card and wallet money (plan 017), counting by note and coin, and storage.

## Tasks

### T1 Returns
- [x] T1.1: Any sequence of partial returns adds up exactly to the original, over 100,000 cases
- [x] T1.2: Returning zero, less than zero or more than is left is refused
- [x] T1.3: The original rate and amounts are used, not today's rate

### T2 Business date
- [x] T2.1: 1:00 am counts towards the day before, and 5:00 am towards the new day
- [x] T2.2: Works for a time given in UTC or any other zone, and for a day that starts at midnight

### T3 Cash closing
- [x] T3.1: The example in specification section 7 gives 41,500 expected and 500 short
- [x] T3.2: Each holder is closed separately, and collecting 12,000 but handing in 11,000 gives 1,000 short
- [x] T3.3: A negative movement or count is refused

## Acceptance criteria

- [x] AC-1: Returning a sale in any random sequence of parts adds up exactly to the original, over 100,000 cases
- [x] AC-2: Returning more than was sold is refused, counting earlier returns
- [x] AC-3: The closing example in specification section 7 gives 41,500 expected and 500 short
- [x] AC-4: The rider example gives 1,000 short, without the word *rider* in the engine
- [x] AC-5: A sale at 1:00 am belongs to the previous business date, and one at 5:00 am to the new one

## Result

Closed on 28 December 2026. All criteria are proven by tests that run on every commit.

- AC-1: `Any_sequence_of_returns_adds_up_to_the_original`, 100,000 random cases.
- AC-2: `Returning_more_than_is_left_is_refused`.
- AC-3 and AC-4: `CashClosingTests`. The word check of plan 001 confirms that no business word is in the engine.
- AC-5: `BusinessDayTests`.

The settlement part of CAL-12 follows in plan 017. While closing, a speed test failed at random because other tests used every processor core. Speed tests now run alone. The target did not change.
