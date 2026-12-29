# 018 Tax queue and Punjab connector

Status: done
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

- [x] AC-1: Accepted, refused, slow, no answer and service-off are each tested against the simulator with the right status
- [x] AC-2: No answer after sending gives *Uncertain*, and it is not resent automatically
- [x] AC-3: The operator never waits more than 5 seconds
- [x] AC-4: Queued invoices survive a restart and are sent in order
- [x] AC-5: A return waits until its sale has a tax number
- [x] AC-6: Test-mode receipts are clearly marked, and test and live settings cannot be mixed
- [x] AC-7: `Engine.Core` is not changed
- [x] AC-8: No test contacts a real tax address

## Result

A sale of a connected business gets its tax number by itself, usually before the receipt appears. When the tax service is slow, off or gives no clear answer, selling goes on, and nothing is ever sent twice by itself. The manager sees in the header how many bills need a decision, and can enter the number or send a bill again.

| Criterion | Test |
|---|---|
| AC-1 | `Every_way_to_fail_ends_in_the_right_status_and_no_second_request`, `A_sale_gets_its_number_by_itself_and_soon`, `Invoices_that_waited_while_the_service_was_off_go_out_in_order_after_a_restart` |
| AC-2 | `Without_an_answer_it_is_uncertain_and_never_sent_again`, `A_program_that_stops_while_it_waits_for_an_answer_stops_soon_and_does_not_send_again` |
| AC-3 | `Nobody_waits_longer_than_five_seconds_and_a_late_number_still_gets_onto_the_receipt`, `While_the_service_is_off_the_receipt_does_not_wait_for_it` |
| AC-4 | `Invoices_that_waited_while_the_service_was_off_go_out_in_order_after_a_restart` |
| AC-5 | `A_return_is_sent_only_after_its_sale_has_a_number` |
| AC-6 | `The_receipt_appears_with_its_tax_number_and_stays_marked_as_a_test`, `Wrong_settings_are_refused`, `A_number_used_for_testing_cannot_be_used_for_real_sales_or_the_other_way_round` |
| AC-7 | No file of `Engine.Core` differs from the end of plan 017 |
| AC-8 | The rules for test sources, and `Invoices_never_go_to_another_computer` |

**Changed on the way**

- A connector gets the whole document and not its ID, because it sees no database. It also says whether a typed number can be one of its authority.
- A number that arrives after the receipt appeared is still added, as long as the receipt was not printed.
- At first, each sale read all invoices that wait. After a week without the service, a sale took 16 ms instead of 3 ms, and more with each day. The next one is now found by an index, and a test with 14,000 waiting invoices keeps it so.
- Tests pass emptied databases on to each other, because the check before a commit had reached its 30 seconds.

About 60 deliberate mistakes were tried. Several went unnoticed at first, and the tests are stricter now. Two change nothing that a test could see, and that the list ends at 200 bills is not tested.

**Not proven, and for the owner to decide**

- Only a simulator was used, written from PRA's published document. PRA's own program follows in plan 023 and needs access from PRA.
- PRA's document names only the code for success, and no way to ask whether an invoice already arrived. So a person has to look it up after a lost answer.
- To ask PRA or a tax adviser: the rate when one part is paid in cash, whether a receipt may be given while its number is missing, the payment mode of wallets and Raast, and the tax codes of dishes.
- The settings for tax (number of each counter, tax codes) have no screen yet.
- The receipt shows the number, but no QR code yet (plan 020).
- The Urdu words need a native reader.
