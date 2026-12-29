# 023 Punjab tax test with PRA

Status: waiting
Depends on: 022
Requirements: TAX-4, TAX-6, TAX-10
Needs from owner: A test POS ID from the PRA portal of a registered business, and a tax adviser's answers to specification section 15

## Problem

The Punjab connector is written from a document. Only PRA's own software can prove it works and is accepted.

## What to build

- Test against PRA's software in test mode
- Changes for the answers to the open questions in specification section 15

## What PRA's documents already say

Read on 2026-12-29: the user manual of the POS component 1.0 (January 2026) and the technical specification 1.2. Neither may be copied into this project.

- **Test access**: a business that is registered with PRA makes test POS IDs itself in the portal, under POS Client Registration. PRA's program is then installed with "Sandbox", the test POS ID and its token. Testing and real use need different IDs, and only one of them can be installed at a time.
- **Each counter** is registered with its name, MAC address and IP address, under its branch. A fixed address for the main computer avoids doubts here too.
- **Mixed payments** have a payment mode of their own, 5. The rate for such a bill is not mentioned.
- **An unanswered request**: PRA's program lists every invoice on its own dashboard, also those that it has not passed on yet. So a manager can look there, on the same computer.
- **Without internet**, PRA's program keeps invoices and passes them on later. Whether it always gives a number at once is not said clearly, so it has to be tried.
- **Vendors**: the registration asks for the name of the software and its vendor, and neither is compulsory. An approval of vendors is not mentioned. That is no proof that there is none.
- **A second way** sends invoices from a server straight to PRA. For real invoices, PRA must allow the address of that server first. It is not built, because each restaurant's own computer can use PRA's program.

Still to be asked: the rate of mixed payments, whether a receipt may be given while its number is missing, the mode of wallets and Raast, and the approval of vendors. PRA answers at eims@pra.punjab.gov.pk and wants the PNTN and POS ID in the question.

## Acceptance criteria

- [ ] AC-1: PRA's test mode accepts a sale and a credit note from the real PC
- [ ] AC-2: The answers about pending receipts, mixed payments, unanswered requests and vendor approval are written down with their source
- [ ] AC-3: The tax rates show who confirmed them and when
- [ ] AC-4: Any approval PRA requires has been received

## Result

_Not started._
