# Engine Technical Requirements

Version 0.3, draft of 28 December 2026. Based on [ENGINE.md](ENGINE.md) version 0.5.

## 1. How to read this

The specification describes how the engine works. This document lists what must be technically true, so each point can be tested.

- **Must:** version 1 is not finished without it.
- **Should:** expected. Leaving it out needs a written reason.
- **Later:** not in version 1, but nothing in version 1 may block it.

**Checked by:** *Unit* = calculation test. *Storage* = test on both databases. *System* = test of running programs. *Build* = automatic check when compiling. *Manual* = done by a person.

Speeds and sizes are **targets we chose**, not measurements. They are confirmed or corrected in step 2 of the work, on a real low-cost PC.

## 2. Expected size

| | Per site | Cloud, 500 businesses |
|---|---|---|
| Sites | 1 | 1,500 (assumes 3 each) |
| Sales per day | up to 2,000 | 750,000 (assumes 500 per site) |
| Busiest period | 10 per minute | 42 sales per second (60% of the day within 3 hours) |
| Events | about 5 per sale | about 210 per second at the busiest time |
| Items | 50,000 | - |
| Stations and screens | 10 | - |
| History kept on site | 2 years | At least 6 years |

## 3. Platform

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| PLT-1 | The engine is written in C# for .NET 10, the long-term support version, supported until November 2028 | Must | Build |
| PLT-2 | `Engine.*` libraries run unchanged on Windows, Linux and macOS. Only `App.Windows` may use Windows features | Must | Build |
| PLT-3 | The site database is SQLite and the cloud database is PostgreSQL 17 or later | Must | Storage |
| PLT-4 | The site node runs in two ways: inside the Windows app, or as a Windows service when other devices use it | Must | System |
| PLT-5 | It runs on 64-bit Windows 10 or later with 4 GB of memory, 2 processor cores and 20 GB of free disk space | Must | Manual |
| PLT-6 | The Windows app includes .NET, so nothing else has to be installed | Must | Manual |
| PLT-7 | x64 Windows is supported. ARM64 Windows is also built, for testing on Apple Silicon Macs | Should | Build |

## 4. Structure

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| ARC-1 | `Engine.Core` uses no database, network, file or clock. Time and new IDs are passed in | Must | Build |
| ARC-2 | No `Engine.*` library refers to a `Modules.*` library, and no module refers to another | Must | Build |
| ARC-3 | Modules refer only to `Engine.Contracts` | Must | Build |
| ARC-4 | No domain word from an agreed list appears in `Engine.*` names or database columns | Must | Build |
| ARC-5 | All changes go through `IEngine.ExecuteAsync`. No screen or module writes to engine tables | Must | Build |
| ARC-6 | Site and cloud use the same compiled engine libraries, not two versions of the code | Must | Build |
| ARC-7 | Third-party packages are few, free for commercial use, fixed to exact versions and listed in one file | Must | Build |

## 5. Data

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| DAT-1 | Money is `decimal` in code. `float` and `double` are not allowed for money or quantity, except when a tax authority's format demands them at the moment of sending | Must | Build |
| DAT-2 | Databases store money as whole paisa and quantity as whole thousandths, in 64-bit integers. SQLite cannot add up decimal values exactly | Must | Storage |
| DAT-3 | IDs are UUID version 7 and are created by the node or device making the record | Must | Unit |
| DAT-4 | Times are stored in UTC. Business dates are stored separately as plain dates | Must | Unit |
| DAT-5 | Every cloud table holding business data has a business ID, and PostgreSQL row-level security blocks access to other businesses | Must | Storage |
| DAT-6 | Sales, payments, credit notes, movements, closings and events can only be added. The database refuses updates and deletes, using triggers in SQLite and permissions in PostgreSQL | Must | Storage |
| DAT-7 | Attributes are stored as JSON with their definition's name. Unknown attributes are kept, not dropped | Must | Storage |
| DAT-8 | A sale stores its own copy of item names, prices, rates, discount basis and labels used on the receipt | Must | Unit |
| DAT-9 | Text supports Urdu everywhere, including search | Must | Storage |
| DAT-10 | Database structure changes are numbered steps that run automatically and are tested on a copy with 2 years of data | Must | Storage |
| DAT-11 | Finished sales are kept in the cloud for at least 6 years. *Confirm the legal period with a tax adviser* | Must | Manual |

## 6. Calculation

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| CAL-1 | Rounding is to 2 places, halves away from zero, and happens only at the steps named in specification 5.1 | Must | Unit |
| CAL-2 | Line amounts, discounts and tax always add up exactly to the bill totals | Must | Unit |
| CAL-3 | A whole-bill discount is shared by rounding the *running* share, so no line goes below zero | Must | Unit |
| CAL-4 | Price excluding tax: `tax = round(amount x rate / 100)` | Must | Unit |
| CAL-5 | Price including tax: `net = round(amount x 100 / (100 + rate))` and `tax = amount - net` | Must | Unit |
| CAL-6 | Discount basis is a setting per authority: tax after discount, or before discount | Must | Unit |
| CAL-7 | Tax-inclusive prices together with tax before discount are refused, until an authority's rule for that case is known | Must | Unit |
| CAL-8 | Different lines on one bill may have different tax categories and rates | Must | Unit |
| CAL-9 | If no rate is configured for the category, payment kind and date, the sale is refused with a clear message | Must | Unit |
| CAL-10 | A return uses the original sale's rate and basis. When the last part is returned, the credit notes add up exactly to the original | Must | Unit |
| CAL-11 | The same input gives the same result on every platform and language setting | Must | Unit |
| CAL-12 | Expected cash, difference and settlement status follow specification section 7, for every cash holder | Must | Unit |

## 7. Commands and transactions

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| CMD-1 | One command is one database transaction, holding the records, stock, audit entry, events and module changes | Must | Storage |
| CMD-2 | Repeating a command ID returns the first result and changes nothing, however much later it arrives | Must | Storage |
| CMD-3 | The same command ID with different content is refused | Must | Storage |
| CMD-4 | A site processes one changing command at a time, in the order received | Must | Storage |
| CMD-5 | Invoice and event numbers are given inside the transaction, so a failed command leaves no gap | Must | Storage |
| CMD-6 | Errors have a fixed code for programs and a readable message for people | Must | Unit |
| CMD-7 | A module that fails or takes longer than 2 seconds cancels the command. Nothing is half-saved | Must | System |
| CMD-8 | No outside network call happens inside a transaction | Must | Build |
| CMD-9 | If the PC clock is earlier than the last sale, the operator is warned and the event is recorded | Must | Unit |

## 8. Synchronisation

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| SYN-1 | Selling works fully with no internet for at least 30 days | Must | System |
| SYN-2 | Events are sent in order, in compressed batches of up to 500 events or 1 MB | Must | System |
| SYN-3 | Repeated, delayed or out-of-order batches never change totals | Must | System |
| SYN-4 | With a working connection, a sale reaches the cloud within 10 seconds | Should | System |
| SYN-5 | After a failure, retries wait longer each time, up to 5 minutes, with random variation so sites do not all reconnect together | Must | System |
| SYN-6 | 7 offline days of 2,000 sales each are sent within 10 minutes on a 2 Mbps connection | Should | System |
| SYN-7 | Settings are applied as one unit. An interrupted download leaves the old settings working | Must | System |
| SYN-8 | Each day, site and cloud compare record counts and totals per business date, and report any difference | Must | System |
| SYN-9 | The owner and operator can see when the last sync succeeded | Must | Manual |
| SYN-10 | A replaced site node is refused by the cloud, and its unsent records can still be recovered by support | Must | System |
| SYN-11 | Orders can be handed from cloud to site. An order is never lost, doubled or owned by both | Must | System |

## 9. Tax connection

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| TAX-1 | Submissions are kept in a queue in the database and survive a restart | Must | System |
| TAX-2 | A sale is saved before it is submitted. A failed submission never loses or changes the sale | Must | System |
| TAX-3 | The operator waits at most 5 seconds for a tax number. After that the sale continues with its status shown | Must | System |
| TAX-4 | If a request may have been received but no answer arrived, its status is *Uncertain* and it is not resent automatically unless the authority prevents duplicates | Must | System |
| TAX-5 | Every request and reply is stored, with passwords and keys removed | Must | Storage |
| TAX-6 | Test and live modes cannot be mixed. Receipts from test mode are clearly marked | Must | System |
| TAX-7 | A credit note is submitted only after its original sale has a tax number | Must | Unit |
| TAX-8 | Submissions are sent from the site node, one at a time for each station registration | Must | System |
| TAX-9 | A new authority is added as a new connector, with no change to `Engine.Core` | Must | Build |
| TAX-10 | Going live needs a confirmed rate, showing who confirmed it and when | Must | Unit |

## 10. Receipts and printing

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| RCP-1 | The engine returns receipt content as data, with no paper size, font or printer command | Must | Build |
| RCP-2 | A receipt is built only from what was saved with the sale. Renaming or repricing an item later changes nothing except the marks for a duplicate and the tax status | Must | Unit |
| RCP-3 | A receipt for an unpaid or cancelled order is refused | Must | Unit |
| RCP-4 | Copy numbers are given inside the transaction. Every copy after the first is marked Duplicate, with its number, time and operator | Must | Storage |
| RCP-5 | Every copy is recorded in the audit log, with who, when, and paper or digital | Must | Storage |
| RCP-6 | A copy sent by the cloud for a site's sale is always marked Duplicate | Must | System |
| RCP-7 | The receipt shows its tax status, so a pending or rejected one never looks like an issued tax invoice | Must | Unit |
| RCP-8 | Printing starts after the sale is saved. A printer failure never cancels, changes or delays a sale | Must | System |
| RCP-9 | Module notes cannot change lines, tax or totals | Must | Unit |
| RCP-10 | Jobs are saved in the same transaction as the change that caused them, and wait in a queue that survives a restart | Must | Storage |
| RCP-11 | A job that may already have printed is printed again only with the mark Reprint | Must | System |
| RCP-12 | Printers, paper sizes (58 mm, 80 mm, A4) and layouts can change without changing `Engine.*` | Must | Build |

## 11. Reports

The list of standard reports is in specification section 7.1.

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| RPT-1 | Site and cloud run the same report code, and the same records give the same figures on both databases | Must | Storage |
| RPT-2 | For the same period and sites, the sales summary, sales by item, payments and tax reports agree exactly | Must | Unit |
| RPT-3 | Reports use the business date | Must | Unit |
| RPT-4 | The figures of a closed day do not change. Only tax and settlement status may | Must | Storage |
| RPT-5 | Cloud reports show each site's last sync and mark days with missing records as incomplete | Must | System |
| RPT-6 | Reports can only read. Modules receive a read-only interface, not database access to engine tables | Must | Build |
| RPT-7 | A module can add a report without any change to the engine | Must | System |
| RPT-8 | Permission and site limits apply to every report, including those from modules | Must | System |
| RPT-9 | The engine returns typed columns and rows. Charts, PDF and Excel files are made in the app | Must | Build |
| RPT-10 | A sale still meets PRF-1 while a report is running | Must | System |
| RPT-11 | A sentence about what works or not is only given when the difference is clear and both periods are whole weeks with the same number of selling days. Otherwise the reason is given | Must | Unit |
| RPT-12 | Each such sentence names its figures and the report that shows them, and both agree | Must | Storage |
| RPT-13 | What goods cost, and the profit, can only be read and changed by an owner | Must | Storage |

## 12. Modules

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| MOD-1 | Within an edition, modules are switched on per business in settings, without a separate program version. An edition is the program for one kind of business | Must | System |
| MOD-2 | Each module's tables start with its own name, and it manages their structure changes | Must | Storage |
| MOD-3 | Switching a module off hides it but deletes nothing | Must | System |
| MOD-4 | Labels are looked up by engine name and language, and fall back to the engine name | Must | Unit |
| MOD-5 | Every module passes a shared set of tests supplied with the engine | Must | System |
| MOD-6 | A module states which engine versions it supports, and a mismatch stops start-up with a clear message | Must | Unit |
| MOD-7 | Modules are written by us and shipped with the program. Loading modules from other companies is not supported | Must | Manual |

## 13. API

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| API-1 | Site and cloud nodes offer the same commands and queries over HTTP with JSON | Must | System |
| API-2 | The API is described in an OpenAPI file, generated from the code | Must | Build |
| API-3 | Web addresses carry a version, such as `/v1/`. Breaking changes need a new version | Must | Manual |
| API-4 | Money is sent as text, such as `"1900.00"`, so no program rounds it by accident | Must | Unit |
| API-5 | Lists are returned in pages of at most 200 records | Must | System |
| API-6 | Screens receive live updates from the site node, and fall back to asking every 5 seconds | Should | System |

## 14. Security

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| SEC-1 | The engine checks permissions for every command and query, whatever the screen shows | Must | System |
| SEC-2 | Every device is approved once by a manager, has its own key, and can be blocked | Must | System |
| SEC-3 | Operators sign in with a PIN on an approved device, and this works offline. 5 wrong attempts lock it for 5 minutes | Must | System |
| SEC-4 | Owners sign in to the cloud with a password and a second step | Must | System |
| SEC-5 | PINs and passwords are stored only as slow, salted hashes | Must | Unit |
| SEC-6 | All internet traffic uses TLS 1.2 or later, and certificates are always checked | Must | System |
| SEC-7 | Traffic inside the site is encrypted. Each site has its own certificate authority, which a tablet installs once: [decisions/tablet-connections.md](decisions/tablet-connections.md) | Should | System |
| SEC-8 | Tax keys and passwords are encrypted using Windows protection on site and a key service in the cloud | Must | System |
| SEC-9 | Audit entries are chained by SHA-256, and a tool can check the whole chain | Must | Unit |
| SEC-10 | Logs never contain PINs, passwords, keys or full phone numbers | Must | System |
| SEC-11 | Packages are checked for known security problems on every build | Must | Build |
| SEC-12 | Our support staff can view a business's data only with the owner's permission, and every visit is recorded | Must | Manual |
| SEC-13 | Guests without an account can only read published items, send an order and see their own order. Requests are limited per phone and per spot, and codes can be cancelled | Must | System |
| SEC-14 | Our own team sees no sales, customers or secrets of a business. Each of its people can do only what their role allows, and every change is kept with their name | Must | Integration |

The licence of a site (specification 8.6) never stands in the way of SYN-1: each renewal is valid for 35 days, so a site sells for 30 days without internet. It is signed with ECDSA P-256, and the programs only know the public keys. A site that was replaced (SYN-10) gets no renewal any more.

## 15. Speed

Measured on the minimum PC in PLT-5, with 2 years of data. "95%" means 95 out of 100 attempts are at least this fast.

| ID | Action | Target (95%) | Level |
|---|---|---|---|
| PRF-1 | Complete a sale, not counting the tax service | 200 ms | Must |
| PRF-2 | Find an item among 50,000, by name or code | 100 ms | Must |
| PRF-3 | Calculate a 100-line bill | 5 ms | Must |
| PRF-4 | Daily closing with 2,000 sales | 3 seconds | Must |
| PRF-5 | Site node ready after starting | 10 seconds | Should |
| PRF-6 | Memory used by the site node | under 500 MB | Should |
| PRF-7 | Cloud receives events continuously | 500 per second | Must |
| PRF-8 | Owner's daily report for 10 sites | 2 seconds | Should |
| PRF-9 | 30-day report for one site, 60,000 sales | 5 seconds | Should |
| PRF-10 | Receipt content ready after the sale is saved | 50 ms | Should |

All are checked by *System* tests.

## 16. Reliability

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| REL-1 | After a sudden power cut, no confirmed sale is lost and no half-saved sale exists. SQLite uses write-ahead logging with full disk syncing | Must | System |
| REL-2 | The database is checked at start-up. If damaged, selling stops and recovery steps are shown | Must | System |
| REL-3 | An encrypted backup is made every night without stopping sales, and the last 14 are kept | Must | System |
| REL-4 | Restoring an old backup can never reuse invoice or event numbers | Must | System |
| REL-5 | A replacement PC is selling again within 60 minutes | Should | Manual |
| REL-6 | Warnings appear when free disk space is below 2 GB, or when nothing has synced for 24 hours | Must | System |
| REL-7 | The cloud is available 99.5% of each month. Selling at sites is not affected when it is down | Should | Manual |
| REL-8 | Cloud data can be restored to any moment in the last 7 days, and this is practised every 3 months | Must | Manual |

## 17. Logs and updates

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| OPS-1 | Logs are structured, kept for 30 days on site, and limited to 500 MB | Must | System |
| OPS-2 | One ID links a command across screen, site, tax connector and cloud | Must | System |
| OPS-3 | Our support view shows each site's version, last sync, waiting tax submissions and errors | Must | Manual |
| OPS-4 | Windows programs and updates are digitally signed. Unsigned updates are refused | Must | System |
| OPS-5 | Updates install outside business hours, back up first, and return to the old version if start-up fails | Must | System |
| OPS-6 | The cloud is updated before sites and accepts every event version ever released | Must | System |
| OPS-7 | New versions go to a few sites first, then to everyone | Should | Manual |

## 18. Code quality

| ID | Requirement | Level | Checked by |
|---|---|---|---|
| QLT-1 | Every change is built and tested automatically on Windows and Linux before it is accepted | Must | Build |
| QLT-2 | Compiler warnings are treated as errors, and null checking is on | Must | Build |
| QLT-3 | Every *Must* requirement has at least one test that names its ID, or a dated manual check | Must | Build |
| QLT-4 | Every rule in `Engine.Core` is tested, and at least 95% of its code branches are covered | Must | Build |
| QLT-5 | Unit tests finish within 30 seconds, and all other automatic tests within 10 minutes | Should | Build |
| QLT-6 | Tests never contact a live tax authority | Must | Build |

## 19. Open technical questions

| Question | Affects | Decide by |
|---|---|---|
| Does Punjab's service offer any way to ask whether an invoice was already received? | TAX-4 | Before the Punjab connection |
| Must the cloud be hosted in Pakistan? | REL-7, SEC-8 | Before choosing a host |
| Which hardware do target restaurants really have? | PLT-5, all of section 15 | During owner visits |
| Which receipt printers must be supported, and can they print Urdu? Belongs to `App.Windows`, not the engine | RCP-12 | Before step 5 |

## 20. Link to the specification's "Ready when" list

| Specification section 12 | Covered by |
|---|---|
| 1. Worked examples and random bills | CAL-1 to CAL-12 |
| 2. Same tests on both databases | PLT-3, DAT-2, DAT-6 |
| 3. Power cut during a sale | CMD-1, REL-1 |
| 4. Seven days offline | SYN-1, SYN-6, SYN-8 |
| 5. Repeated and out-of-order messages | CMD-2, SYN-3 |
| 6. Businesses cannot see each other | DAT-5, SEC-1 |
| 7. Sale within 0.2 seconds | PRF-1 |
| 8. Punjab test mode | TAX-1 to TAX-8 |
| 9. Domain-free test | ARC-2, ARC-4, MOD-5 |
| 10. Reprinted receipt | RCP-2, RCP-4 |
| 11. Reports agree | RPT-1, RPT-2 |
