# 016 Cloud and owner's reports

Status: doing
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
- [ ] T3.1: Sales, money received, shortages and exceptions by site agree with the reports of the site
- [ ] T3.2: Each reason for an incomplete day is shown. 10 sites take less than 2 seconds

### T4 Receipts from the cloud
- [ ] T4.1: Always Duplicate, counted in the report, and never in the way of the site's own copies

### T5 Support
- [ ] T5.1: Nobody opens a business without the owner's code. A visit can only look, is recorded, and ends with the permission

### T6 The owner's pages
- [ ] T6.1: On a phone, an owner joins, reads the report, changes a price and the staff, and allows support, in English and Urdu

### T7 Load and six years
- [ ] T7.1: 500 events a second for 5 minutes are received
- [ ] T7.2: The program cannot delete a sale, whatever its age

## Acceptance criteria

- [ ] AC-1: Every API call is tried with another business's ID, and every one fails
- [ ] AC-2: The nightly report shows sales, money received, shortages and exceptions by site, and marks unsynced sites as incomplete
- [ ] AC-3: A receipt sent by the cloud is marked Duplicate
- [ ] AC-4: The report for 10 sites opens within 2 seconds. The cloud receives 500 events a second for 5 minutes
- [ ] AC-5: Support cannot open a business without permission, and each visit is recorded
- [ ] AC-6: No automatic process deletes sales younger than 6 years

## Result

_Not started._
