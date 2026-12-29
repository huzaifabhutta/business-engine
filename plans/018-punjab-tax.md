# 018 Tax queue and Punjab connector

Status: doing
Depends on: 013
Requirements: TAX-1, TAX-2, TAX-3, TAX-4, TAX-5, TAX-6, TAX-7, TAX-8, TAX-9, RCP-7
Needs from owner: none

## Problem

Each sale may need a tax number from PRA, but a slow or broken tax service must not stop the queue at the counter or create duplicate invoices.

## What to build

- Submission queue in the database
- Punjab connector written from PRA's published document, and a simulated PRA service for tests
- Manager's list of pending, rejected and uncertain invoices

**Not in this plan:** proof against PRA's own software (plan 023).

## Design

- **`Engine.Core` stays as it is.** Settings get `TaxSubmission`: the mode, the authority's number for each station, and a classification code for each tax category. Its mode must be the mode of the site.
- **Queue:** a sale or return and its place in the queue are saved together. `tax_submissions` only ever grows. Where a document stands is still said by `document_tax` alone. Its place is repeated there, so that the next one is found at once, however many wait.
- **Evidence:** `tax_exchanges` keeps each request before it is sent, and then the reply. A request without a reply after a restart means *Uncertain*. Both tables go to the cloud, so they survive a broken PC.
- **`ITaxConnector`** gets the whole document, not only its ID, because a connector sees no database. It says what prevents sending, writes the request, sends it, and recognises a tax number. What it writes never holds passwords.
- **`TaxSender`** in `Engine.Runtime` runs in the site node only: one invoice at a time for each registration, in order. It changes records only by commands that no screen can send.
- **Not sent for certain** (service off, code missing) stays *Pending* and is tried again. **Everything else without a clear answer** is *Uncertain*.
- A return waits for the number of its sale. A return of a sale that needed no number needs none either.
- **`Connectors.Punjab`** is a library of its own that knows only `Engine.Contracts`. It talks to PRA's program on this computer and refuses every other address.
- **At the counter** the page waits up to 4.5 seconds for the number, then shows the receipt with its status.
- **The manager** sees all invoices without a number and why. For an uncertain one: look it up at PRA, then enter its number or send it again.
- Not built: screens for tax settings, drawing the QR code (plan 020), connectors of other authorities, stored passwords (Punjab's local program needs none).

## Tasks

### T1 The queue
- [x] T1.1: A sale or return of a connected site is saved as *Pending* with its place in the queue, and one of any other site as *Not required*
- [x] T1.2: Settings that mix test and live are refused, and so is a registration that was already used in the other mode
- [x] T1.3: A request is saved before it is sent and completed with the reply, and only for a document that waits. Its reply is kept, whatever comes later
- [x] T1.4: A place in the queue can never be changed or removed, and a stored exchange can never be removed

### T2 Sending
- [x] T2.1: Invoices are sent in order, one at a time for each registration, and a slow registration does not hold up another
- [x] T2.2: What was cut off between sending and the answer becomes *Uncertain* and is not sent again
- [x] T2.3: What was certainly not sent stays *Pending*, with the reason, and is tried again
- [x] T2.4: A return is sent only after its sale has a number. Test invoices are never sent by a live site, nor live ones by a test site

### T3 Punjab
- [x] T3.1: A sale and a return are written as in PRA's document, and the amounts of every request add up
- [x] T3.2: Accepted, refused, slow, no answer, unreadable answer and service off give the right status against the simulator
- [x] T3.3: The connector refuses an address outside this computer, and no test names a real one

### T4 In the site program
- [x] T4.1: The site node sends by itself after a sale, and goes on after a restart
- [x] T4.2: Nobody can send the program's own tax commands over the network

### T5 The manager's decisions
- [x] T5.1: A manager lists the invoices without a number with their reasons, and an operator cannot
- [x] T5.2: An uncertain or refused invoice can be sent again or given its number by a manager, with a record of who did it. No other invoice can

### T6 On the screen
- [x] T6.1: After paying, the receipt appears with the tax number, or after at most 5 seconds with its status
- [x] T6.2: The manager's page works in English and Urdu on tablet and desktop, and a test receipt stays marked when it has a number

## Acceptance criteria

- [ ] AC-1: Accepted, refused, slow, no answer and service-off are each tested against the simulator with the right status
- [ ] AC-2: No answer after sending gives *Uncertain*, and it is not resent automatically
- [ ] AC-3: The operator never waits more than 5 seconds
- [ ] AC-4: Queued invoices survive a restart and are sent in order
- [ ] AC-5: A return waits until its sale has a tax number
- [ ] AC-6: Test-mode receipts are clearly marked, and test and live settings cannot be mixed
- [ ] AC-7: `Engine.Core` is not changed
- [ ] AC-8: No test contacts a real tax address

## Result

_Not started._
