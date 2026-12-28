# 014 Sync from site to cloud

Status: doing
Depends on: 013
Requirements: SYN-1, SYN-2, SYN-3, SYN-4, SYN-5, SYN-6, SYN-8, SYN-9
Needs from owner: none

## Problem

The owner needs figures from every branch, while each branch must keep selling when the internet fails.

## What to build

- The audit log goes to the cloud too. It holds the command ID, which links a command across screen, site and cloud (OPS-2)
- Event sending in order, in compressed batches, with retries
- Cloud receiver that ignores repeats and asks for gaps
- Daily comparison of counts and totals

## Design

- The site keeps an **outbox**: a numbered list of every row that changed. The database itself writes it, in the same transaction, so no store and no module can forget it. New modules are sent without any extra code.
- Events and audit entries are rows too, so one order and one mechanism serve them all. Entries leave the outbox when the cloud confirms them. Without a cloud, nothing is kept.
- A **batch** ends between two commands, so the cloud never shows half a sale. It holds up to 500 events or 1 MB, and is compressed.
- The cloud applies entries strictly in order and remembers the last number. It skips repeats and asks for what is missing. A fingerprint of the entry before shows when a database was swapped or restored.
- A site that already has records, or a cloud that lost some, begins with a **complete copy** through the same outbox.
- The **daily comparison** counts and adds up every sent table by business date on both sides, at the same number.
- `Engine.Storage` holds the outbox (SQLite) and the receiving side (PostgreSQL). `Engine.Sync` (new) sends, waits and retries. `App.Cloud` (new) is the program that receives. It knows each site by a key, and accepts one computer for each site.
- PINs, sign-ins and locks never leave the site.
- Not built: anything from the cloud to the site (015), signing in to the cloud and reports for owners (016), replacing a computer (019), hosting (024). Until plan 015, items and settings are copied up as well.

## Tasks

### T1 The site remembers what to send
- [x] T1.1: Everything a command changed waits in one piece, also in tables of modules, and nothing waits after a refusal or without a cloud
- [x] T1.2: A batch ends between two commands and keeps its limits. A complete copy holds what was there before

### T2 The cloud receives
- [x] T2.1: Entries are applied once and in order. Repeats change nothing, and a gap is asked for
- [x] T2.2: Another business, an unknown table and a swapped database are refused

### T3 Sending over the internet
- [x] T3.1: The site program sends to the cloud program with its key, compressed, and only over a safe connection
- [x] T3.2: After a failure it waits longer each time, up to 5 minutes, and never exactly as long as other sites

### T4 Daily comparison
- [x] T4.1: A missing or changed record in the cloud is found, with its table and business date

### T5 On the screen
- [ ] T5.1: Staff see when the last sync succeeded, how much waits, and what is wrong

### T6 Hard tests
- [ ] T6.1: 7 and 30 days offline, repeats and mixed order, 200 cuts, and 14,000 sales over 2 Mbps

## Acceptance criteria

- [ ] AC-1: A site sells for 7 simulated days offline, then syncs. Totals are identical
- [ ] AC-2: 30 simulated days offline do not stop or slow selling
- [ ] AC-3: Every batch sent twice and in mixed order changes no totals
- [ ] AC-4: The connection is cut at 200 random moments. Nothing is lost or doubled
- [ ] AC-5: 7 days of 2,000 sales each are sent within 10 minutes at a simulated 2 Mbps
- [ ] AC-6: A record removed from the cloud copy on purpose is found by the daily comparison
- [ ] AC-7: The last successful sync is visible on screen

## Result

_Not started._
