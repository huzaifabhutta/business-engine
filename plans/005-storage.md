# 005 Storage and transactions

Status: doing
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
- [ ] T3.1: A document is read back exactly as it was saved, from the tables and from its event
- [ ] T3.2: A clock earlier than the last sale gives a warning and an event
- [ ] T3.3: New IDs are version 7 and in order of time

### T4 Items
- [ ] T4.1: Urdu names are saved and found, also when typed with Arabic letters or without vowel marks
- [ ] T4.2: Attributes nobody defined are kept

### T5 Separation and boundaries
- [ ] T5.1: On PostgreSQL, a query without a filter sees only its own business, on every table
- [ ] T5.2: Tests fail if a table with business data has no business ID, or a column has a domain word
- [ ] T5.3: Only the command engine can start a transaction, and nothing inside it uses the network

### T6 Hard tests
- [ ] T6.1: 1,000 kills during sales leave no lost confirmed sale, no half sale and no gap
- [ ] T6.2: A structure change works on 2 years of data

## Acceptance criteria

- [ ] AC-1: The same storage tests pass on SQLite and on a temporary PostgreSQL
- [ ] AC-2: The process is killed during a sale 1,000 times. No half-saved or lost confirmed sale is found
- [ ] AC-3: Repeating a command returns the first result. The same ID with different content is refused
- [ ] AC-4: A failed command leaves no gap in invoice or event numbers
- [ ] AC-5: Direct SQL `UPDATE` and `DELETE` on a finished sale are refused by both databases
- [ ] AC-6: With row-level security on, one business cannot read another's rows, even when the query forgets the filter
- [ ] AC-7: Urdu names can be saved and found by search
- [ ] AC-8: A clock set earlier than the last sale gives a warning and a recorded event

## Result

_Not started._
