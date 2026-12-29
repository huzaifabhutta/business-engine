# 026 Order handover from cloud to site

Status: done
Depends on: 016, 021
Requirements: SYN-11
Needs from owner: none

## Problem

Orders that start on a customer's phone arrive in the cloud, but the branch has to prepare them. If both sides can change an order, it gets lost or made twice.

## What to build

- Handover as described in specification 6.1: requested, accepted, refused or timed out
- Order status sent back to the cloud as it changes
- Items marked as sold out at the site shown quickly in the cloud

**Not in this plan:** any page for customers (plan 027).

## Acceptance criteria

- [x] AC-1: The connection is cut at 200 random moments during handover. No order is lost, doubled or changed by both sides
- [x] AC-2: An order that is not answered in time is not made later by accident, and the customer sees what happened
- [x] AC-3: A status change at the site is visible in the cloud within 3 seconds
- [x] AC-4: An item marked sold out at the site is refused with a clear message
- [x] AC-5: A site without contact is shown as closed for these orders

## Design

- **Who decides**: only the cloud says whether an order was handed over, in one step that cannot be undone. The first of accepted, refused, withdrawn and timed out counts, by the clock of the cloud. So both sides never own it.
- **`OrderRequest`** (cloud only, table `order_requests`): the order as the customer sent it, until when an answer counts, and how it ended. `RequestOrder` and `WithdrawRequest` are commands of the program in the cloud. Pages for customers use them (plan 027).
- **Taking over**: staff accept at the site, which checks the order there and notes the answer. The site then tells the cloud, and only after the cloud agrees does it create the order, under the same ID. The cloud lists an order as handed over until it arrives with the normal records. So whatever is cut off, the site hears of it again, and creates it only once.
- **One question for everything** (`/v1/sync/requests`): it brings the answers of the site and gets the list of what waits. The cloud holds the question for up to 25 seconds until something changes, so a request arrives at once. The same question proves that the site has contact. Without one for 2 minutes, the site is closed for these orders.
- **Commands of the program**: taking over needs the reactions of modules, such as the kitchen ticket, but nobody is signed in. A new kind of handler gets a moment without a person. The API never offers it.
- **Sold out**: `sold_out` holds items or single variants, for today or until somebody brings them back. The site refuses them in new orders, and the cloud gets the list with the normal records.
- **Quicker sending**: the site sends shortly after each change, and no longer only every 2 seconds.
- **Another site** after a refusal is a new request there. Nothing moves between sites.
- **Not built**: pages for customers and for waiting orders (plan 027), and more than one program in the cloud. With several, a request would reach the site up to 25 seconds late.

## Tasks

### T1 Sold out
- [x] T1.1: Staff mark an item or one variant for today or until they bring it back. New orders with it are refused by name, and orders that have it already stay
- [x] T1.2: The cloud knows it after the normal sending

### T2 Sold out on the screens
- [x] T2.1: It can be switched in the browser, and all screens show it, also the Windows app and in Urdu

### T3 Requests in the cloud
- [x] T3.1: A request is checked and kept. One for a site without contact, or for something sold out, is refused with a clear message
- [x] T3.2: Accepting, refusing, withdrawing and running out of time exclude each other, also at the same moment

### T4 Requests at the site
- [x] T4.1: A request reaches the site within a second, and leaves its list when it ended elsewhere
- [x] T4.2: An accepted request becomes an order with everything that belongs to it, such as the kitchen ticket. A refused one never does

### T5 Cut connections
- [x] T5.1: The connection is cut at 200 random moments, and each request ends in exactly one way on both sides

### T6 Status for the customer
- [x] T6.1: The cloud shows a change of the status within 3 seconds

## Result

An order that begins on the internet is kept in the cloud until a site answers. The site hears of it at once, staff accept or refuse it, and only after the cloud has confirmed the answer does it become an order with its kitchen ticket. The customer's side sees each step. Staff can also mark a dish or one size as sold out, on every screen and in the cloud. **There is no page for customers yet, and no screen where staff see waiting orders** (plan 027).

| Criterion | Test |
|---|---|
| AC-1 | `However_often_the_connection_is_cut_each_order_ends_in_one_way_that_both_sides_agree_on`: about 200 cuts in four ways, and about 100 orders that end in all four ways |
| AC-2 | `Nobody_hears_that_time_ran_out_while_an_answer_could_still_count`, `Whatever_happens_first_to_a_request_counts_and_nothing_after_it`, `A_customer_reads_what_happened_and_whether_the_site_is_open` |
| AC-3 | `The_customer_sees_each_step_of_the_order_within_three_seconds`, with the real programs of site and cloud on one computer |
| AC-4 | `What_the_site_would_refuse_is_refused_in_the_cloud_already_with_the_name_of_what_is_sold_out`, `Staff_cannot_accept_what_the_site_cannot_make_and_a_refusal_needs_a_reason` |
| AC-5 | `A_site_without_contact_for_two_minutes_gets_no_requests_until_it_asks_again`, `A_customer_reads_what_happened_and_whether_the_site_is_open` |

**Changed on the way**

- The site sends its records about a third of a second after a change, instead of every 2 seconds. While the cloud is in trouble, it still waits longer each time.
- A site program that is connected to the cloud could not be stopped twice without an error. Now it can.
- The closing check found that a slow sign-out in the Windows app could send the next person back from the PIN screen to the list of people. Now it does not.
- It also found that a stopped site program could leave its records open, if it was stopped just after its start. Now it closes them first.
- In the Windows app, a late answer could replace a newer one on the control panel and on the cash screen. Now the newest one stays.
- A page stayed empty if a finger rested on the screen while the language changed. That was an old mistake, and it is repaired.
- The site forgot after each cut what it already knew. That was not needed, and it hid mistakes from the tests, so it is gone.
- Some older tests read logs or requests while these were still written, and failed now and then. They wait now. The tests for printing at a site are a program of their own, because each program has only 30 seconds before a commit.

**Limits**

- The cloud must be a single program. With several, a request could arrive up to 25 seconds late, but never twice.
- A site has 5 minutes to answer, and is closed for these orders after 2 minutes without contact. Both are fixed numbers.
- A price that changes after staff accepted does not change that order.
- Selling something that is sold out directly at the counter, without an order, is not refused.
- If the clock of the cloud is corrected, a request that ran out can stay on the screens of the site for up to 25 seconds. Answering it has no effect.
