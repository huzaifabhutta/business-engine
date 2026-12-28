# 012 Restaurant: kitchen tickets

Status: done
Depends on: 011
Requirements: RCP-10, RCP-11
Needs from owner: none

## Problem

Kitchens cook the wrong thing, or miss a change, when orders are shouted or handwritten.

## What to build

- Tickets sent to a kitchen, bar or other named place, by menu group
- Added and cancelled items sent as separate tickets
- Kitchen screen in the browser

## Design

- The engine keeps only a queue of jobs for named places. It knows nothing about kitchens, dishes or menus. Everything else here is in `Modules.Restaurant`.
- General changes to the engine, each with another user besides restaurants:
  a module can queue a job in the same transaction (altering, packing), and a module can say how much of a line was started, so that the engine asks for a reason and permission before that part is taken away (tailoring, prepared medicine).
- The engine records such a cancellation for the owner's report, because taking items off a bill is a common way to steal.
- `Place` is a kitchen or bar, with a screen, a printer or both. Each part of the menu names one place, or none.
- The module remembers what was sent for each line. After every change of an order it sends only the difference: new, more, fewer or gone. Saving twice therefore sends nothing.
- A place cannot be switched off while a part of the menu still uses it, or its dishes would never be cooked.
- The kitchen screen reads the module's own list and is told of changes by the live updates that exist already.
- Not built: holding courses back, cooking times, sounds, and the printer itself (plan 020).
- The engine first called a job a *ticket*. The owner found that too close to restaurants, so it was renamed, and *ticket* is now a word that the engine may not use.

## Tasks

### T1 Engine
- [x] T1.1: A module can queue a job, and it disappears if the change that caused it fails
- [x] T1.2: Started work is only taken off an order, or cancelled with it, with a reason and permission, and the owner's report shows it

### T2 Sending to places
- [x] T2.1: Kitchens and bars can be managed, and each part of the menu names one
- [x] T2.2: Only the difference is sent, one job for each place, also after moving and joining
- [x] T2.3: Jobs wait while the printer is off, survive a restart, and a possible repeat is marked

### T3 Screens
- [x] T3.1: The kitchen screen shows a new order within 1 second, and finished ones can be brought back
- [x] T3.2: A waiter can take a sent dish off with a manager's PIN and a reason, and the kitchen sees it

## Acceptance criteria

- [x] AC-1: Sending an order twice never cooks it twice. Only new items are sent
- [x] AC-2: Cancelling a sent item needs a reason and permission, and the kitchen sees it
- [x] AC-3: One order for the kitchen and bar makes one ticket for each
- [x] AC-4: Tickets wait while the printer is off and survive a restart. A possible repeat is marked Reprint
- [x] AC-5: The kitchen screen shows a new order within 1 second

## Result

Orders go to the kitchen or bar by themselves when they are saved, on a screen, on paper or both. Each place gets only its own dishes, and only what changed.

**Proof:** 24 tests of the module run on both databases, and 4 tests play waiter, kitchen and manager in Chrome. In five orders in a row, each was on the kitchen screen within a second after the waiter pressed Send. Fourteen protections were broken on purpose in a copy. One break went unnoticed at first (a ticket on the screen that did not follow its guests to another table), so the test was sharpened, and now all fourteen are noticed.

**Found while testing**

- Two jobs made in the same millisecond could be printed in the wrong order. IDs now also count, so they always sort in the order in which they were made.
- Events that a module causes made the engine fail. Reactions now only follow what the command itself did.
- When a whole order was cancelled, the places were told in a random order.
- Joining an order that nobody accepted yet would have cancelled dishes that were already being made.

**General changes to the engine, with a reason besides restaurants**

| Change | Another user |
|---|---|
| Modules can queue jobs with a change | A tailor's alterations, packing an online order |
| `IStartedWork`: started work is only taken off with a reason and permission | Tailoring, medicine that was already prepared |
| *Ticket* is now called *job*, and the engine may not use the old word | Every business |

**Known limits**

- No printer was connected. Jobs wait, survive a restart and carry the mark for a possible repeat, but putting *Reprint* on paper belongs to plan 020 and a real printer to plan 022.
- A part of the menu without a kitchen is told to nobody. The menu shows a mark there, but does not forbid it.
- The kitchen screen makes no sound and holds no courses back.
- The report shows the manager who approved a cancellation. The waiter is only on the order itself.
- The new Urdu words were not checked by a native reader either.
