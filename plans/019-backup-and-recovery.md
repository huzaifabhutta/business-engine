# 019 Backup, recovery and health

Status: doing
Depends on: 016
Requirements: REL-2, REL-3, REL-4, REL-6, SYN-10, OPS-3
Needs from owner: none

## Problem

Branch computers fail. A restaurant that loses its records, or cannot sell for a day, will not stay a customer.

## What to build

- Encrypted nightly backups, and restore
- Replacing a site computer from the cloud
- Damage check at start-up, health warnings and a support view

## Design

- **A new node always counts anew.** Events are numbered for each node already. Invoice numbers get the same protection: only the first computer of a site uses `LHR-1-000001`. Every later one adds a code of its own made from its node ID, such as `LHR-1-7KQM2-000001`. `site_nodes` keeps the codes. The station itself stays the same, so its cash drawer and tax registration go on.
- **Backup** (`Engine.Storage/Backups`): SQLite copies one moment while others write. The copy is checked, compressed, encrypted with a recovery key (AES-256-GCM in parts), written, read back, and only then an old one is removed. Made after 4:00 at night, or at the next start.
- **Restore** happens while the program is stopped, gives a new node ID, and sets the old files aside. Nothing is deleted. Invoices that waited for a tax number become *Uncertain*, because they may have been sent since.
- **Replacement** (`--replace`): support makes a code in the cloud, which blocks the old computer at once. The new one downloads table after table, goes on after a break, and compares all totals before it is used.
- **Recovery** (`--recover`): what the old computer had not sent is replayed at the new one, which sends it to the cloud. So records still travel in one direction. A day that is closed stays as it is: late records count for the open day.
- **Access** (`--renew-access`): PINs and browser keys do not leave a computer, so the owner gets a new PIN and the counter a link that connects it once.
- **Damage:** checked at each start and in each nightly copy. A damaged database is not opened, and every page shows what to do.
- **Health:** `site_health` holds what the program sees of its computer, and goes to the cloud. `Engine.Core` decides what is worth a warning. Support lists all sites with `App.Cloud --sites`.
- Not built: windows for these steps (plans 020 and 021), repair of damaged files, backups of the cloud (plan 024).

## Tasks

### T1 Numbers of a new computer
- [x] T1.1: The first computer of a site numbers invoices as before, and any other one under a code that no earlier one had
- [x] T1.2: The codes go to the cloud with the other records

### T2 Backup
- [x] T2.1: A backup made while sales are saved holds one moment, and gives identical totals
- [x] T2.2: Nobody can read it without the key, and a changed or shortened file is noticed
- [x] T2.3: One is made each night, or at the next start. The last 14 are kept, and nothing is removed when the new one is not good
- [x] T2.4: The site program makes them by itself, also in another folder

### T3 Restore
- [x] T3.1: A backup is restored with its key, and the files that were there are kept
- [x] T3.2: After restoring the same old backup twice, no invoice or event number is used again
- [x] T3.3: Invoices that waited for a tax number are not sent again by themselves

### T4 Damage
- [x] T4.1: With a damaged database nothing can be sold, and every page shows the steps in both languages
- [x] T4.2: A database that is fine starts as before, and the check is fast enough for years of sales

### T5 Warnings
- [x] T5.1: Staff see a warning below 2 GB, after 24 hours without sync, and after 2 days without a backup
- [x] T5.2: Each warning disappears by itself when the cause is gone

### T6 Replacement
- [ ] T6.1: A new computer gets every record from the cloud, also over a connection that breaks, and sells on
- [ ] T6.2: The old computer is refused from the moment that support makes the code
- [ ] T6.3: The owner can sign in at the counter with a new PIN and a link that works on this computer

### T7 Recovery of unsent records
- [ ] T7.1: Sales that the old computer had not sent reach the new one and the cloud once, however often it is repeated
- [ ] T7.2: A closed day does not change, and nothing that was changed at the new computer is lost
- [ ] T7.3: A tax number that only the old computer knew is taken over, so that the invoice is not sent twice

### T8 Support view
- [ ] T8.1: Support sees version, last sync, waiting tax submissions, errors and warnings of each site

## Acceptance criteria

- [ ] AC-1: A backup is made while sales continue, and restores to identical totals
- [ ] AC-2: Restoring an old backup never reuses an invoice or event number
- [ ] AC-3: A replacement node continues selling, the old one is refused, and its unsent sales can be recovered
- [ ] AC-4: A damaged database stops selling and shows clear recovery steps
- [ ] AC-5: Warnings appear for low disk space and 24 hours without sync

## Result

_Not started._
