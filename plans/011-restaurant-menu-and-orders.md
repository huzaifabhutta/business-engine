# 011 Restaurant: menu, tables and orders

Status: done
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

## Design

- General changes to the engine, each with another user besides restaurants:
  attributes on lines (alteration note, dosage), `JoinOrders` (two online orders in one delivery), `ListItems` (any catalogue screen), `FindContacts` (any phone order), and who works at a site (any sign-in screen).
- `Modules.Restaurant` owns areas, tables, menu groups, sizes and extras. The engine keeps the dish as an item, and the order. The table is an attribute of the order, so moving is a normal change with its version check.
- Every dish has at least one size, and the price comes from the size and its extras. The module checks the price when a line is added, not when it is paid, because a menu can change while guests eat.
- Two waiters: the engine refuses an order that is based on an old version. The screen then loads it and adds its own dishes again.
- `App.Screens` holds the pages as plain HTML, CSS and JavaScript inside the program. No framework and no build step. All words come from the engine's labels or one word list, in English and Urdu.
- Browser tests use Playwright (Microsoft, Apache 2.0, tests only) with the Chrome that is installed.

## Tasks

### T1 Engine
- [x] T1.1: Lines keep their attributes through order, sale, return and database
- [x] T1.2: Two orders are joined completely or not at all, with their advances
- [x] T1.3: Screens can list items, find contacts, and see who can sign in

### T2 Restaurant module
- [x] T2.1: Areas, tables, menu groups, sizes and extras can be managed by those who may
- [x] T2.2: A wrong price, size, extra or table is refused, and a later change of the menu leaves open orders alone
- [x] T2.3: The module passes the rules for every module

### T3 Screens
- [x] T3.1: A new tablet asks, is approved, and staff sign in
- [x] T3.2: Orders at a table, to take away and by phone can be placed and changed, moved and joined
- [x] T3.3: Two waiters change one order at the same time, and nothing is lost
- [x] T3.4: The owner manages menu and tables

### T4 Real browser
- [x] T4.1: The path is played in Chrome at tablet and desktop width, and the pictures are checked by eye
- [x] T4.2: No screen shows an engine word such as Item or Operator

## Acceptance criteria

- [x] AC-1: An order can be opened on a table, changed, moved to another table, and joined with another order
- [x] AC-2: Half and full sizes have their own prices, and extras add to the price
- [x] AC-3: Two waiters changing the same order do not lose each other's items
- [x] AC-4: Screens show *Dish* and *Cashier*, never *Item* and *Operator*
- [x] AC-5: The screens are tried in a real browser at tablet and desktop width, with screenshots checked
- [x] AC-6: No `Engine.*` file is changed for a restaurant reason. Any general change is written down with its reason

## Result

Waiters and cashiers take orders at tables, to take away and by phone, in a browser on any device at the site, in English and Urdu.

**Proof:** 23 tests play the screens in Chrome, and the pictures were looked at in tablet and desktop width. Sixteen protections were broken on purpose in a copy. Two breaks went unnoticed at first, so tests were added, and now all sixteen are noticed.

**Found while testing:** a dish added while an order was being saved was lost, a late answer could replace a newer list, a new site showed an error instead of a message, and the API file left out the commands of modules. All are fixed and tested.

**General changes to the engine, with a reason besides restaurants**

| Change | Another user |
|---|---|
| Attributes on lines | Alteration note for clothing, dosage for a pharmacy |
| `JoinOrders` | Two online orders in one delivery |
| `IOrderCheck` | A pharmacy that wants a prescription before an order |
| `ListItems`, `FindContacts`, and stock tracking in `ItemInfo` | Any catalogue screen and any phone order |
| `/v1/site` with staff, labels and tax categories, and `FindSiteAsync` | Any sign-in screen |

**Known limits**

- The Urdu words were not checked by a native reader. Rare refusals from the engine are in English only.
- The screens show the total before tax. The bill with tax belongs to plan 013.
- Splitting a bill needs a new engine command, because moved lines must keep their old prices. Plan 013.
- A dish is saved with two commands. If the second fails, saving again repairs it.
- A new business is set up by a command, not on a screen. Demo data comes in plan 013, the Windows app in plan 020.
- Tried only in Chrome on a Mac, not on a real tablet. Traffic inside the site is not encrypted yet (SEC-7).
