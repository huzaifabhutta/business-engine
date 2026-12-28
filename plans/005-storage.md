# 005 Storage and transactions

Status: todo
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
