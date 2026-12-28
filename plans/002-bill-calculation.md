# 002 Bill calculation

Status: todo
Depends on: 001
Requirements: CAL-1, CAL-2, CAL-3, CAL-4, CAL-5, CAL-6, CAL-7, CAL-8, CAL-9, CAL-11, DAT-1, TAX-10, PRF-3, QLT-4
Needs from owner: none

## Problem

A bill that is wrong by even one rupee, or uses a guessed tax rate, costs the owner money and trust, and can cause trouble with the tax authority.

## What to build

- `Money` and `Quantity` value types that cannot be mixed up or hold extra decimal places
- Tax rules with authority, category, payment kind, start date and who confirmed them
- Bill calculator: line and bill discounts, prices with or without tax, both discount bases, mixed tax categories

## Acceptance criteria

- [ ] AC-1: Every example in specification 5.3 gives exactly the stated figures
- [ ] AC-2: 100,000 random bills always add up, and no line goes below zero
- [ ] AC-3: A missing rate refuses the bill and names the authority, category, payment kind and date
- [ ] AC-4: Tax-inclusive price with tax before discount is refused
- [ ] AC-5: Results are the same under English, Urdu and German language settings
- [ ] AC-6: An unconfirmed rate is refused in live mode and allowed in test mode
- [ ] AC-7: A 100-line bill is calculated within 5 ms on this Mac
- [ ] AC-8: At least 95% of code branches in `Engine.Core` are covered

## Result

_Not started._
