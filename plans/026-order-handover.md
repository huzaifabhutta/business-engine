# 026 Order handover from cloud to site

Status: doing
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

- [ ] AC-1: The connection is cut at 200 random moments during handover. No order is lost, doubled or changed by both sides
- [ ] AC-2: An order that is not answered in time is not made later by accident, and the customer sees what happened
- [ ] AC-3: A status change at the site is visible in the cloud within 3 seconds
- [ ] AC-4: An item marked sold out at the site is refused with a clear message
- [ ] AC-5: A site without contact is shown as closed for these orders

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
- [ ] T4.1: A request reaches the site within a second, and leaves its list when it ended elsewhere
- [ ] T4.2: An accepted request becomes an order with everything that belongs to it, such as the kitchen ticket. A refused one never does

### T5 Cut connections
- [ ] T5.1: The connection is cut at 200 random moments, and each request ends in exactly one way on both sides

### T6 Status for the customer
- [ ] T6.1: The cloud shows a change of the status within 3 seconds

## Result

_Not started._
