# 011 Restaurant: menu, tables and orders

Status: todo
Depends on: 010
Requirements: ARC-2, ARC-4, DAT-7
Needs from owner: none

## Problem

Waiters and cashiers lose orders and mix up tables when these are kept on paper or in memory.

## What to build

- For the sign-in screen: the names of the staff for an approved device, and a way to give a new tablet the address and the IDs of business and site (plan 010 needs them in every request)
- A check of the price of each variant. The engine's discount limit does not know it (plan 007)
- `Modules.Restaurant` with areas, tables, menu groups, sizes and extras such as *extra cheese*
- Dine-in, takeaway and phone orders
- Browser screens for the menu, table plan and order taking

## Acceptance criteria

- [ ] AC-1: An order can be opened on a table, changed, moved to another table, and joined with another order
- [ ] AC-2: Half and full sizes have their own prices, and extras add to the price
- [ ] AC-3: Two waiters changing the same order do not lose each other's items
- [ ] AC-4: Screens show *Dish* and *Cashier*, never *Item* and *Operator*
- [ ] AC-5: The screens are tried in a real browser at tablet and desktop width, with screenshots checked
- [ ] AC-6: No `Engine.*` file is changed for a restaurant reason. Any general change is written down with its reason

## Result

_Not started._
