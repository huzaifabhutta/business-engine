# 003 Returns and daily closing

Status: todo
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

## Acceptance criteria

- [ ] AC-1: Returning a sale in any random sequence of parts adds up exactly to the original, over 100,000 cases
- [ ] AC-2: Returning more than was sold is refused, counting earlier returns
- [ ] AC-3: The closing example in specification section 7 gives 41,500 expected and 500 short
- [ ] AC-4: The rider example gives 1,000 short, without the word *rider* in the engine
- [ ] AC-5: A sale at 1:00 am belongs to the previous business date, and one at 5:00 am to the new one

## Result

_Not started._
