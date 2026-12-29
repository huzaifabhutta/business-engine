# 017 Matching card and wallet money

Status: doing
Depends on: 016
Requirements: CAL-12
Needs from owner: none

## Problem

Card, Raast and wallet payments can go missing for days, and nobody notices because cash is all that gets counted.

## What to build

- Import of settlements from a file or by hand
- Matching by reference, then amount and date, with known fees
- Unmatched money report

**Not in this plan:** direct bank connections. Real statement files are needed later to add each bank's format.

## Design

- **Only the cloud** has settlements. They belong to the business, not to one site, because one account often receives the money of several.
- `Engine.Core/Settlements` holds the rule: `SettlementMatcher` compares the payments of one method with the money received. It knows no database and no clock.
- **Order:** a person's decision, then the reference, then amount and date. Below the reference, a match needs to be the only one possible from both sides. Otherwise all possible ones are shown and a person decides.
- **The reference proves more than the amount.** Equal references with another amount, or different references with an equal amount, are never matched silently, because that could hide missing money.
- **Results are not stored.** They are worked out for each question, so a sale that arrives late counts by itself. Stored are the money received and each decision (match, undo, set aside), which only ever get added.
- **Terms by method:** fee in percent, fixed fee and the normal number of days, each valid from a date. A new fee does not touch older sales.
- **Import:** a file with separated columns (CSV). The person says which column is which. A line counts as known when method, date, amount and reference are the same, and as often as it is in the file. So the same or an overlapping file adds nothing.
- A paid back amount is negative on both sides. The report "Unmatched money" and the nightly report use the same rule.
- Not built: bank connections, formats of single banks, Excel files, one payout for many sales, and more than one wallet company as separate methods.

## Tasks

### T1 The rule for matching
- [x] T1.1: Matched, waiting, missing and unknown are decided as in the specification, with fees, paid back amounts and dates at the limit
- [x] T1.2: Where more than one match is possible, or reference and amount disagree, nothing is matched and the possible ones are named
- [x] T1.3: A decision of a person comes before every rule, and an undone match does not come back by itself

### T2 Reading a statement file
- [x] T2.1: Dates and amounts as Pakistani statements write them are read, and lines that cannot be read are named instead of left out silently

### T3 Money received
- [x] T3.1: Money is entered by hand or imported. The same file twice, or an overlapping one, adds nothing new
- [x] T3.2: Terms are saved by method and from a date. Only an owner can do this, only in the cloud, and nothing received can be changed or deleted

### T4 Decisions
- [ ] T4.1: One question gives the state of every payment and all money received, whatever period is asked for
- [ ] T4.2: A match can be made and undone, and money can be set aside with a reason. Each action is recorded with the person

### T5 The report
- [ ] T5.1: "Unmatched money" is offered in the cloud only and agrees with the owner's page and the nightly report

### T6 The owner's page
- [ ] T6.1: On a phone, an owner imports a file, decides between two matches, undoes one and changes the fee, in English and Urdu

## Acceptance criteria

- [ ] AC-1: Matched, waiting, missing and unknown are each shown correctly in a prepared example
- [ ] AC-2: Two equally possible matches are left for a person to decide
- [ ] AC-3: Importing the same file twice changes nothing
- [ ] AC-4: A wrong match can be undone, and both actions are recorded

## Result

_Not started._
