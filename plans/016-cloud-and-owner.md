# 016 Cloud and owner's reports

Status: done
Depends on: 015
Requirements: SEC-4, SEC-12, DAT-5, DAT-11, RCP-6, RPT-5, PRF-7, PRF-8
Needs from owner: none

## Problem

Owners with several branches want one clear answer each night without phoning every manager.

## What to build

- Cloud program with owner sign-in using a second step
- Owner's nightly report across sites, in a phone-sized page
- Menu, price and staff management
- Support access only with the owner's permission

**Not in this plan:** sending by WhatsApp, which needs an account and message fees to be agreed first.

## Design

- The cloud runs the **same engine and API** as a site, but offers only what the cloud owns: settings, menu, prices, staff, reports and receipts. Selling online is not possible. A test names every command that is offered.
- **Accounts** are for owners. An owner joins with a link that works once: a name, a password, and an authenticator app as the second step. No messages are sent, so there are no fees. A new link replaces a lost phone.
- 5 wrong attempts lock the account for 5 minutes. A code of the second step works once. Its secret is encrypted with a key that is not in the database.
- Every request is checked again: the person must still be an owner at that site. The database itself shows one business only.
- **Nightly report:** one question gives all sites of the business. A day is **complete** only when its closing has arrived and the last comparison found no difference. Otherwise the report says why not, and since when nothing came.
- **Receipts from the cloud** are always Duplicate. They are counted in a table of the cloud, because the site goes on numbering its own copies.
- **Support:** the owner allows it for 24 hours and reads out a code. A member of support needs that code and a key of their own. They can only look, each visit is recorded and the owner sees it. The owner can end it at any time.
- The owner's pages are made for a phone and share the parts for reports, receipts and the menu with the site.
- **Six years:** nothing deletes sales, and the database refuses it to the program.
- Not built: accounts for managers, sending by WhatsApp or email, PINs from the cloud.

## Tasks

### T1 Accounts with a second step
- [x] T1.1: An owner joins once with a link, then signs in with password and second step. Wrong, repeated and old codes are refused, and 5 wrong attempts lock the account
- [x] T1.2: Someone who is not an owner any more is refused at once. No password or secret can be read in the database

### T2 The API in the cloud
- [x] T2.1: Only what the cloud owns is offered, and every address fails with the ID of another business
- [x] T2.2: A price and a member of staff changed over the internet reach the site

### T3 The nightly report
- [x] T3.1: Sales, money received, shortages and exceptions by site agree with the reports of the site
- [x] T3.2: Each reason for an incomplete day is shown. 10 sites take less than 2 seconds

### T4 Receipts from the cloud
- [x] T4.1: Always Duplicate, counted in the report, and never in the way of the site's own copies

### T5 Support
- [x] T5.1: Nobody opens a business without the owner's code. A visit can only look, is recorded, and ends with the permission

### T6 The owner's pages
- [x] T6.1: On a phone, an owner joins, reads the report, changes a price and the staff, and allows support, in English and Urdu

### T7 Load and six years
- [x] T7.1: 500 events a second for 5 minutes are received
- [x] T7.2: The program cannot delete a sale, whatever its age

## Acceptance criteria

- [x] AC-1: Every API call is tried with another business's ID, and every one fails
- [x] AC-2: The nightly report shows sales, money received, shortages and exceptions by site, and marks unsynced sites as incomplete
- [x] AC-3: A receipt sent by the cloud is marked Duplicate
- [x] AC-4: The report for 10 sites opens within 2 seconds. The cloud receives 500 events a second for 5 minutes
- [x] AC-5: Support cannot open a business without permission, and each visit is recorded
- [x] AC-6: No automatic process deletes sales younger than 6 years

## Result

Owners can now see and change their business on a phone, from anywhere. They join with a link that works once, and sign in with a password and an authenticator app. Reports, bills, receipts, the menu, the table plan, the staff and access for support are there in English and Urdu.

**Proof**

| | |
|---|---|
| AC-1 | Every address of the cloud is tried with the ID of another business, and each refuses. A new address fails the test until it does too |
| AC-2 | All figures of the day are compared with the reports of the site. Each day is final, or says why not: still open, not closed, no contact, still sending, differences, never connected |
| AC-3 | A receipt from the cloud is a duplicate even if the site has given out none |
| AC-4 | The day of 10 sites with 100,000 bills opens in 0.2 s. For 5 minutes, 100 sites sent 500 events a second, which are 3,250 rows. 95% of the messages were saved within 16 ms, the slowest after 174 ms. PostgreSQL wrote to the disk as carefully as in real use |
| AC-5 | Support needs a code that the owner reads out, and a key of its own. Visitors can only look. Each visit is recorded with name and reason, and ends with the permission |
| AC-6 | The databases refuse the program to delete a sale of any age. A test lists every table from which it deletes at all |

57 deliberate mistakes were tried. Two were not noticed at first, and their tests are stricter now. With both real programs, the whole way from the link to a changed name at the site worked. The name took 61 s.

**Found while testing**

- Two copies of a receipt in a row had the same number.
- The row with the tax number of a sale could be deleted. It can now change, but not disappear.
- After saving a price, the page went on showing the old one, because the cloud does not report changes as a site does.
- Reports were cut off on a phone. The test measured only the page, not the part of it that scrolls. The same stricter test now watches the screens at the counter.

- The first full check failed. The new load test ran beside other tests that measure time. Such tests now run alone, as in the other programs. No limit was changed.
- The same check found a real fault in the pages, first taken for a busy computer. When a change from another device arrived while a finger was on a button, the press was lost, or it reached the button that had moved there: touching table 4 opened table 3. A place under a finger now waits until the finger is lifted.

**Decisions**

- "500 events" are counted as events of the engine, not as rows. The cloud takes 6 to 7 times as many rows.
- The table plan is online too, because a site cannot change it any more once the cloud manages the settings.
- The suite sends the load for 10 seconds. `LOAD_SECONDS=300` measures the full 5 minutes.

**Known limits**

- The load was measured on one Mac, with the cloud, its database and all senders on it. The real server is measured in plan 024.
- PINs are only set at the site, so a new person needs an owner there once.
- `ENGINE_SECRET_KEY` must be kept safe in a second place. Without it, every owner has to be invited again.
- Only a proxy on the same computer is believed about who is asking. Plan 024 has to look at this again.
- The 6 years are to be confirmed with a tax adviser. A native reader has not checked the new Urdu text.
