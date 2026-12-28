# 026 Order handover from cloud to site

Status: todo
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

## Result

_Not started._
