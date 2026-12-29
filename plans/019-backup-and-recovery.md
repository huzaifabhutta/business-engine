# 019 Backup, recovery and health

Status: done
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
- [x] T6.1: A new computer gets every record from the cloud, also over a connection that breaks, and sells on
- [x] T6.2: The old computer is refused from the moment that support makes the code
- [x] T6.3: The owner can sign in at the counter with a new PIN and a link that works on this computer

### T7 Recovery of unsent records
- [x] T7.1: Sales that the old computer had not sent reach the new one and the cloud once, however often it is repeated
- [x] T7.2: A closed day does not change, and nothing that was changed at the new computer is lost
- [x] T7.3: A tax number that only the old computer knew is taken over, so that the invoice is not sent twice

### T8 Support view
- [x] T8.1: Support sees version, last sync, waiting tax submissions, errors and warnings of each site

## Acceptance criteria

- [x] AC-1: A backup is made while sales continue, and restores to identical totals
- [x] AC-2: Restoring an old backup never reuses an invoice or event number
- [x] AC-3: A replacement node continues selling, the old one is refused, and its unsent sales can be recovered
- [x] AC-4: A damaged database stops selling and shows clear recovery steps
- [x] AC-5: Warnings appear for low disk space and 24 hours without sync

## Result

Every night the program makes an encrypted backup while the shop goes on selling. When a computer breaks, a new one gets everything from the cloud and the owner can sell again. What the old one had not sent can still be added from its disk. Damaged records stop selling and show what to do, and staff see a warning before the computer lets them down.

| Criterion | Test |
|---|---|
| AC-1 | `A_backup_that_is_made_while_others_sell_holds_one_moment_and_gives_the_same_totals` |
| AC-2 | `The_same_old_backup_restored_twice_never_leads_to_a_number_that_was_used_before` |
| AC-3 | `A_new_computer_gets_every_record_over_a_breaking_connection_and_sells_on`, `The_old_computer_is_refused_from_the_moment_support_makes_the_code`, `What_the_old_computer_had_not_sent_reaches_the_new_one_and_the_cloud_once` |
| AC-4 | `Nothing_can_be_sold_from_damaged_records_and_the_pages_get_all_that_support_needs`, `Every_page_shows_what_to_do_in_both_languages_until_the_records_are_repaired` |
| AC-5 | `Each_limit_has_its_own_warning`, `Staff_see_what_the_computer_needs_until_someone_has_done_it` |

Checked by hand: OPS-3

The two real programs also played it once from the command line: a demonstration restaurant with 612 bills, a backup, a killed program with one unsent cash movement, `--replace`, `--recover` twice, `--sites` and `--restore`. The new computer had everything after 1.3 seconds, and the unsent movement reached it and the cloud once.

Measured with two years of sales (397 MB): checking for damage at the start takes 0.4 seconds. A replacement takes 39 seconds of work, and about one minute with an internet connection of 4 Mbps.

**Changed on the way**

- A computer that was replaced keeps its warning when its connection is gone later. At first, "no connection" took its place.
- An order that was paid at both computers has two sales with the same lines. At first, this stopped the whole recovery.
- A new computer is not blamed for backups that nobody could make before its time.
- The owner of the database can list the sites of all businesses, so that support has one view. The program itself still sees one business at a time.
- The check before a commit ran into its 30 seconds. Test databases with the tables of a module are now used again as well, and two test programs run at a time instead of four. The limit and the tests are the same.

More than 60 deliberate mistakes were tried. About ten went unnoticed at first, and the tests are stricter now.

**Not proven, and for the owner to decide**

- The recovery key of the backups is only in the file `recovery-key` on the same computer. Until a screen shows it, someone has to write it down. Without it, a backup is useless on another computer.
- Replacing, restoring and recovering are typed commands for support. There are no windows for them yet.
- If the old computer sent an invoice to the tax authority and broke before the cloud heard of it, the new one sends it again. The recovery then names such invoices, but cannot undo them.
- Only a killed program and moved files stood for a power cut. A real one, and a real Windows computer, follow in plan 022.
- Backups stay in the shop. A copy in the cloud exists only as the synced records.
- The Urdu words need a native reader.
