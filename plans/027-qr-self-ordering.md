# 027 Guests order by QR code

Status: done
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

- [x] AC-1: From scanning to a sent order takes no app, account or phone number
- [x] AC-2: The whole path is played in a phone-sized browser: order, accept, kitchen ticket, add a second order, ask for the bill, pay and close
- [x] AC-3: Nothing reaches the kitchen from a new table before staff accept it
- [x] AC-4: After the bill is paid, the old page can no longer order until staff accept again
- [x] AC-5: A changed price, quantity below zero or false table code sent from the phone is refused
- [x] AC-6: Too many requests from one phone are slowed down without affecting other tables
- [x] AC-7: Two phones at one table add to the same bill, and each sees the full order
- [x] AC-8: The page is readable in English and Urdu, and its first view is under 500 KB, not counting pictures
- [x] AC-9: No `Engine.*` file knows about tables or QR codes

## Design

- **Catalogue** (`Engine.Contracts/Catalog`): what customers can choose, with variants, options and prices. A module describes its own through `ICatalogSource`, the restaurant its menu. Without one, every active item is offered. The engine adds names and what is sold out.
- **Choices, not lines**: the phone sends only item, variant, options, quantity, note and the price it showed. The engine makes the lines with its own prices, and refuses if the price is another one now.
- **`Modules.SelfOrdering`** knows spots: a name, a channel and the attributes that an order from there gets. For a restaurant, a spot is made for each table. So the module names no other module, and the engine learns nothing of tables or codes.
- **Code**: site, spot, and a signature with a key that each spot has of its own. A new key makes the old print worthless.
- **Phone**: makes a random secret once. Only its hash is kept, with the request. It shows whose order it is, and nothing about the person.
- **Straight through** (`IRequestRule`): a module can accept a request for the person who accepted the first one from this phone, as long as that order is open. It can also name the open order that the new one joins, so that a spot has one bill. If the site refuses it, it waits for the staff like any other.
- **Calls** (waiter, bill): short messages from the cloud to the site with the question that asks for requests. They end when staff tick them off, or by themselves after a while.
- **Limits**: counted in the memory of the cloud, for each phone and for each spot. Not for each internet address, because all guests share the Wi-Fi of the restaurant.
- **Pages**: guests get files of their own from the cloud, English and Urdu. Staff see waiting orders and calls in the browser and in the Windows app, and print the codes from the browser.
- **Pictures**: made small in the browser of the owner before they are sent, and kept as a setting of the item.
- **Not built**: paying on the phone, names or numbers of guests, ordering without internet, and several programs in the cloud.

## Tasks

### T1 Catalogue
- [x] T1.1: A customer can read what a site offers: groups, sizes, extras, prices and what is sold out. Hidden things are missing
- [x] T1.2: A business without a menu offers its active items, without a change to the engine

### T2 Choices
- [x] T2.1: The engine turns choices into the same lines as the staff would, and refuses another price, a quantity of zero or less, and what is not offered

### T3 Spots and codes
- [x] T3.1: Each spot has a code. A changed, foreign or replaced code opens nothing
- [x] T3.2: The module passes the shared tests for modules, and works beside any business type

### T4 Straight through
- [x] T4.1: The first order from a phone waits for the staff. Later ones go to work at once and join the same order, also from a second phone that was accepted
- [x] T4.2: After the bill is paid, or if the business wants to see each order, the next one waits again

### T5 Calls
- [x] T5.1: A call for a waiter or for the bill reaches the site within a second, and leaves the list when it is done

### T6 What guests can reach
- [x] T6.1: Without an account, a phone can read what is offered, order, call, and see its own spot, and nothing else
- [x] T6.2: One phone that asks too often has to wait, and other spots notice nothing

### T7 Page for guests
- [x] T7.1: Choosing, ordering, following and calling work on a small phone in English and Urdu, in less than 500 KB without pictures

### T8 Pictures and descriptions
- [x] T8.1: An owner adds a picture and a few words to a dish, and guests see them

### T9 Staff in the browser
- [x] T9.1: Waiting orders and calls are seen on every page, and are answered there
- [x] T9.2: Codes are printed for all tables or one, and replaced

### T10 Staff in the Windows app
- [x] T10.1: Waiting orders and calls are seen on every screen, and are answered with the keyboard

### T11 The whole evening
- [x] T11.1: Two phones at one table and the staff play everything from the first scan to the paid bill

## Result

Guests scan the code on their table and order in the browser of their own phone, without an app, an account or a number. The first order of each phone waits until somebody of the staff accepts it. What the same guests add later goes straight to the kitchen, and everybody at the table is on one bill and sees all of it. They can call a waiter or ask for the bill. Staff see waiting orders and calls above every page and every screen of the Windows app, and answer them there. An owner switches this on, prints the codes for all tables or one, replaces a code, and adds a picture and a few words to a dish.

| Criterion | Test |
|---|---|
| AC-1 | `Whoever_scans_a_code_sees_the_menu_and_where_they_are_without_any_account`, `A_guest_chooses_orders_follows_and_calls_on_a_small_phone` |
| AC-2 | `Two_phones_at_one_table_and_the_staff_play_everything_from_the_first_scan_to_the_paid_bill`, with five browsers, two of them as small as a phone |
| AC-3 | The same test, and `The_first_order_of_a_phone_waits_and_later_ones_go_to_the_kitchen_at_once_and_on_the_same_bill` |
| AC-4 | The same test, and `After_the_bill_is_paid_the_same_phone_waits_again` |
| AC-5 | `Another_price_than_the_one_of_now_is_refused_and_the_message_names_the_new_one`, `A_quantity_that_nobody_can_order_is_refused`, `A_changed_code_opens_nothing_wherever_it_was_changed`, `What_a_changed_page_sends_is_refused_and_never_breaks_the_program` |
| AC-6 | `A_phone_that_asks_too_often_has_to_wait_and_nobody_else_notices` |
| AC-7 | `Two_phones_at_one_table_order_and_each_sees_the_whole_bill_once_it_was_accepted`, and the test of AC-2 |
| AC-8 | `Everything_can_be_read_in_urdu_from_right_to_left_and_the_phone_remembers_it`; the other test of the page counts the bytes and allows 500,000 |
| AC-9 | The rule for words in `Architecture.Tests`, which now also forbids "guest". Tables and codes are only in `Modules.*` and `App.*` |

**Changed on the way**

- When somebody signed in to the Windows app, the new keys appeared a moment before the new screen, so F12 briefly meant two things. Both come together now.
- Ctrl+G answers guests in the Windows app, because all function keys are taken.
- After the last answer, the list closes by itself.

**Limits**

- Guests need the internet, and so does the restaurant. Without it, staff take the orders as before.
- The printed codes hold the address of the online copy. If that address ever changes, all codes must be printed again. So it must be chosen for good before the first restaurant prints them.
- The codes were read by the reader of macOS from a picture of the page. No real phone has scanned a printed one yet, and nothing has run over a real internet connection.
- In the Windows app, only what it shows and does was tested. How the line looks in a window on Windows was never seen (plan 022).
- The limits for each phone and table are counted in the memory of one cloud program. A restart forgets them. Pictures have no limit of their own.
- Somebody who photographs a code can send orders from elsewhere. They wait for the staff, who see that nobody sits there, and a new code ends it.
- An Urdu speaker has not read the words yet.
