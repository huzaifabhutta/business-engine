# 027 Guests order by QR code

Status: todo
Depends on: 026
Requirements: SEC-13, SEC-1, MOD-5, API-4
Needs from owner: none

## Problem

At busy times guests wait for a menu, wait to order and wait again to add something. The restaurant serves fewer tables, and orders are heard wrongly.

## What to build

- Self-ordering module that works with any business type
- QR code for each table, ready to print, and replaceable if it is misused
- Guest page: menu with pictures and sizes, cart, notes, order status, *call waiter* and *ask for the bill*
- Waiting orders on the staff screen, with accept and refuse

**Not in this plan:** paying on the phone, which needs an account with a payment company. Guests pay the cashier as usual.

## Acceptance criteria

- [ ] AC-1: From scanning to a sent order takes no app, account or phone number
- [ ] AC-2: The whole path is played in a phone-sized browser: order, accept, kitchen ticket, add a second order, ask for the bill, pay and close
- [ ] AC-3: Nothing reaches the kitchen from a new table before staff accept it
- [ ] AC-4: After the bill is paid, the old page can no longer order until staff accept again
- [ ] AC-5: A changed price, quantity below zero or false table code sent from the phone is refused
- [ ] AC-6: Too many requests from one phone are slowed down without affecting other tables
- [ ] AC-7: Two phones at one table add to the same bill, and each sees the full order
- [ ] AC-8: The page is readable in English and Urdu, and its first view is under 500 KB, not counting pictures
- [ ] AC-9: No `Engine.*` file knows about tables or QR codes

## Result

_Not started._
