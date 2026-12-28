# 014 Sync from site to cloud

Status: done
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
- [x] T5.1: Staff see when the last sync succeeded, how much waits, and what is wrong

### T6 Hard tests
- [x] T6.1: 7 and 30 days offline, repeats and mixed order, 200 cuts, and 14,000 sales over 2 Mbps

## Acceptance criteria

- [x] AC-1: A site sells for 7 simulated days offline, then syncs. Totals are identical
- [x] AC-2: 30 simulated days offline do not stop or slow selling
- [x] AC-3: Every batch sent twice and in mixed order changes no totals
- [x] AC-4: The connection is cut at 200 random moments. Nothing is lost or doubled
- [x] AC-5: 7 days of 2,000 sales each are sent within 10 minutes at a simulated 2 Mbps
- [x] AC-6: A record removed from the cloud copy on purpose is found by the daily comparison
- [x] AC-7: The last successful sync is visible on screen

## Result

Every site can now keep a copy of all its records in the cloud. Selling never waits for it. Without internet everything waits at the site, and is sent when the connection is back.

**Proof**

| | |
|---|---|
| 7 days offline with 2,000 sales each | 7.7 MB, 51 s on a simulated 2 Mbps line and 23 s of work. Every row and all eight reports are the same on both sides |
| 30 days offline | 366,000 records wait. 95% of sales within 4.7 ms, before 3.1 ms. All files of the site have 775 MB |
| Batches | Sent twice and in mixed order, and cut 200 times: before a message, in the middle of one, and before its answer. Nothing was lost or doubled |
| Daily comparison | Finds a removed and a changed record, with its table and business day |
| Both real programs | Sent two weeks of the demonstration in two seconds, with the same number of records |

34 deliberate mistakes in the code were all noticed by a test. One more was refused by the compiler.

**Found while testing**

- The cloud read more with every batch, up to 1.2 s for each. It now always takes 0.15 s. A test watches this.
- A text with a zero character was accepted at the site, but PostgreSQL cannot store it. Sending would have stopped for ever. The engine now refuses it at once.
- One comparison in the tests changed the database user each time, which failed when two ran at once.

**Different from the specification in detail:** ENGINE.md 8.2 speaks of events. The site sends every changed row, and events are among them. The rules of 8.2 are the same: one order, no gaps, repeats without effect.

**Known limits**

- Until plan 015, items and settings are copied up as well. Two sites of one business with the same item codes would collide in the cloud.
- Differences are reported at the site and in the cloud, but not repaired by themselves. Items and customers are not compared, because they belong to all sites of a business together.
- After a cloud had to use a backup, it gets a complete copy. Rows that were removed at the site in between can stay in the cloud. The comparison shows them.
- A site that was restored from an old backup is refused by the cloud. Replacing a computer follows in plan 019.
- The key of a site is a plain file that only its user can read. Plan 020 protects it further.
- The program for the cloud speaks no HTTPS itself. The server in front of it does (plan 024). Sites refuse every address without it.
- The new Urdu words were not checked by a native reader.
