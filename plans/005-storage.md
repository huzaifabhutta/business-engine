# 005 Storage and transactions

Status: done
Depends on: 004
Requirements: PLT-3, ARC-5, DAT-2, DAT-3, DAT-5, DAT-6, DAT-7, DAT-9, DAT-10, CMD-1, CMD-2, CMD-3, CMD-4, CMD-5, CMD-8, CMD-9, REL-1
Needs from owner: none

## Problem

A power cut or a double click must never lose a sale, save half of one, or save it twice.

## What to build

- `IEngine` with one transaction per command, and stored results for repeated commands
- SQLite and PostgreSQL storage behind the same interfaces, with numbered structure changes
- Event log with gap-free sequence and invoice numbers
- Database rules that refuse changes to finished records

## Design

- `Engine.Runtime` says what it needs from storage in small interfaces: `IEngineDatabase` starts an `IEngineTransaction`, which gives access to commands, counters, events, documents and items. Only `CommandEngine` starts one.
- `CommandEngine` is the `IEngine`. For each command: wait for its turn at the site, start a transaction, return the stored result if the ID is known, else run the handler, save the result and commit. Any refusal or fault leaves nothing behind.
- `Engine.Storage` has one implementation for both databases. `SqlDialect` holds the few differences.
- Structure changes are numbered SQL files. Two marks in them, `protect` and `open`, create the rules for a table: only adding, or also changing. For PostgreSQL both also separate businesses.
- Money is stored in paisa, quantity in thousandths, times as UTC text.
- PostgreSQL 17 for the tests is a portable copy in `.tools`. The PostgreSQL 14 already on the owner's Mac is not used or changed.
- Not built: the real sale command (plan 006), so tests use a small command of their own.

## Tasks

### T1 Databases and structure
- [x] T1.1: Structure changes run once, in order, on both databases. A changed old step is noticed
- [x] T1.2: Protected tables refuse `UPDATE` and `DELETE` on both databases
- [x] T1.3: SQLite uses write-ahead logging and full syncing

### T2 Command engine
- [x] T2.1: A repeated command returns the first result and changes nothing. The same ID with other content is refused
- [x] T2.2: A failing command leaves no record and no gap in any number
- [x] T2.3: Commands sent at the same moment are done one at a time
- [x] T2.4: A refusal reaches the caller with its code

### T3 Finished documents
- [x] T3.1: A document is read back exactly as it was saved, from the tables and from its event
- [x] T3.2: A clock earlier than the last sale gives a warning and an event
- [x] T3.3: New IDs are version 7 and in order of time

### T4 Items
- [x] T4.1: Urdu names are saved and found, also when typed with Arabic letters or without vowel marks
- [x] T4.2: Attributes nobody defined are kept

### T5 Separation and boundaries
- [x] T5.1: On PostgreSQL, a query without a filter sees only its own business, on every table
- [x] T5.2: Tests fail if a table with business data has no business ID, or a column has a domain word
- [x] T5.3: Only the command engine can start a transaction, and nothing inside it uses the network

### T6 Hard tests
- [x] T6.1: 1,000 kills during sales leave no lost confirmed sale, no half sale and no gap
- [x] T6.2: A structure change works on 2 years of data

## Acceptance criteria

- [x] AC-1: The same storage tests pass on SQLite and on a temporary PostgreSQL
- [x] AC-2: The process is killed during a sale 1,000 times. No half-saved or lost confirmed sale is found
- [x] AC-3: Repeating a command returns the first result. The same ID with different content is refused
- [x] AC-4: A failed command leaves no gap in invoice or event numbers
- [x] AC-5: Direct SQL `UPDATE` and `DELETE` on a finished sale are refused by both databases
- [x] AC-6: With row-level security on, one business cannot read another's rows, even when the query forgets the filter
- [x] AC-7: Urdu names can be saved and found by search
- [x] AC-8: A clock set earlier than the last sale gives a warning and a recorded event

## Result

Done on 2026-12-28. Proof, by acceptance criterion:

- AC-1: every storage test runs on SQLite and on a private PostgreSQL 17.12 that starts and stops with the tests
- AC-2: 1,000 kills during a sale in 24 seconds. Each time the database was opened and checked again: no confirmed sale was missing, none was half-saved, no number was missing. In a first run, 946 sales were undone and 54 were saved just before the kill. The test was also run against an engine broken on purpose, and failed as it should
- AC-3 and AC-4: tested on both databases, also with 20 equal commands at the same moment
- AC-5: both databases refuse `UPDATE` and `DELETE` on all finished records
- AC-6: checked on every table that holds business data, also for adding rows for another business
- AC-7: found with Urdu or Arabic letters, with or without vowel marks
- AC-8: gives a notice and a `clock.behind` event

Found and fixed on the way: event numbers clashed when one computer recorded events for two businesses. Each site now has its own numbers on each computer.

Not proven here: killing a program is not the same as cutting the power. SQLite is set to wait for the disk, but the real test is pulling the plug on a Windows PC (plan 022).
