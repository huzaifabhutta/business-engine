# 029 Easier and better-looking screens

Status: done
Depends on: 028
Requirements: API-6
Needs from owner: none

## Problem

The owner asked for a better look and easier use. A walk through a busy evening on a PC, a tablet and a phone showed what slows people down. Late orders in the kitchen look like new ones, and nothing sounds. Changing 1 naan to 3 takes four taps. On a phone, half of the pages are cut off. Tables do not show whose they are or whether food is ready. Cash needs a keyboard, and reports begin with a dozen buttons.

## What to build

- One fresh look for the browser pages of staff, guests and owners
- Fewer taps and clearer signs for waiters, kitchen, cashier and owner

**Not in this plan:** the Windows app. It draws its own windows, and nobody has seen them yet (plan 022).

## Acceptance criteria

- [x] AC-1: On a phone, a tablet and a PC, every page is reached without scrolling sideways, and it is always visible who is signed in
- [x] AC-2: A waiter changes the number of a dish that was not sent yet with one tap, and sees on the menu how many are in the order
- [x] AC-3: The tables show whose they are, how many are free, and where food is cooking or ready
- [x] AC-4: The kitchen sees without reading which orders wait too long, hears new ones, and sees how many of each dish to make
- [x] AC-5: A cashier takes cash with a number pad on the screen, and sees the change without scrolling
- [x] AC-6: An owner finds a dish by typing, and sees a chart and the figures of a report first, also on a phone
- [x] AC-7: Text has enough contrast (4.5 to 1) and buttons are at least 44 pixels high on all these pages, in English and Urdu, measured by a test

## Design

- **Only `App.Screens/Pages` changes**, still plain HTML, CSS and JavaScript. No engine, no API and no stored data change, so every rule stays where it is.
- **The look** is in the variables at the top of `style.css`. Colour still has a meaning: green is the main action, amber waits, orange waits too long, red is wrong.
- **`frame.js`** makes the frame for staff and owners: the pages stand at the side of a wide screen and at the bottom of a narrow one. A phone shows four, and the rest behind *More*. All alerts are above the page.
- **`icons.js`** draws our own icons as lines. No icon stands alone without words for screen readers.
- **`keypad.js`**: one number pad, for PINs and for cash. A keyboard works as before.
- **Kitchen state of tables** (`restaurant/cooking.js`): read from the tickets that every place already has. "Ready" is shown for 15 minutes, because nobody tells the program when food was served. It can disappear earlier if a kitchen finishes more than 20 orders in that time. Kitchens with only a printer show nothing.
- **Waiting too long** is 15 and 30 minutes, fixed for now. Trials in restaurants (plan 025) show whether each needs its own.
- **The sound** is made by the browser, without a file. Browsers allow it only after a touch, so the page says when it is still silent.
- **The chart** (`chart.js`) is for reports with one row for each day. It repeats the table below it and adds no figures of its own. Above 92 days there is no chart, because the bars would be too thin to touch.
- **Not built:** drawing the real floor plan, marking food as served, pictures of dishes for staff, themes for each restaurant, a dark look.

## Tasks

### T1 Look and frame
- [x] T1.1: Pages stand at the side on a wide screen and at the bottom on a narrow one, and a phone reaches all of them
- [x] T1.2: The person who is signed in is shown at every width, with one tap to sign out
- [x] T1.3: Contrast and height of buttons are measured on every staff page, in both languages

### T2 Taking an order
- [x] T2.1: Plus and minus stand beside each dish that was not sent, and minus takes the last one away
- [x] T2.2: The menu shows how many of each dish are in the order, and all parts of the menu can be seen on a tablet
- [x] T2.3: No message covers a button of the order

### T3 Tables
- [x] T3.1: Staff can show only their own tables, and see how many are free and taken
- [x] T3.2: A table shows that food is cooking, and that it is ready as soon as the kitchen is done

### T4 Kitchen
- [x] T4.1: Orders change their colour and words after 15 and 30 minutes
- [x] T4.2: A new order sounds once on a screen where the sound is on, and never for orders that were there before
- [x] T4.3: How many of each dish are to be made stands above the orders

### T5 Paying
- [x] T5.1: Cash is typed on the screen or on a keyboard, and the change and the button are visible at once on a PC, a tablet and a phone

### T6 Owner and manager
- [x] T6.1: Typing finds a dish in the menu of the owner, and dishes show their picture
- [x] T6.2: A report over several days begins with a chart, and a phone chooses the report from one list

### T7 Guests and owners on a phone
- [x] T7.1: The guest sees in which part of the menu they are, and how many of a dish they have chosen
- [x] T7.2: Contrast and height of buttons are measured on the pages of guests and owners, in both languages

## Result

Done on 2026-12-30. All seven criteria are measured by tests in a real browser, most of them on a phone, a tablet and a PC. Pictures of a demonstration evening were also looked at by eye.

- **Contrast, height of buttons and broken words** are measured on every page of staff, guests and owners, in English and Urdu.
- **Mistakes made on purpose** were noticed by the tests, such as a chart that skips empty days or a kitchen that rings for old orders. One test did not notice its mistake at first, and was made stricter.

Real mistakes found on the way, each with its own commit and test:

- An order that was begun while the pages were still loading could disappear
- The next person could sometimes not sign in directly after someone signed out. The repair of the mistake above had caused this
- The search for updates could fail when an update was taken back at that moment
- The demonstration began with a false warning about backups
- On a phone, names of dishes were broken in two, and "Add more" was dark on dark after a touch

**Limits:** no real phone, tablet or kitchen screen was used, and nobody has heard the new sound in a kitchen. No Urdu speaker has read the words. The Windows app has its own drawing and did not change.
