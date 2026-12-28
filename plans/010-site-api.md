# 010 Site node and web API

Status: todo
Depends on: 009
Requirements: PLT-4, API-1, API-2, API-3, API-4, API-5, API-6, OPS-1, OPS-2, SEC-10, PRF-2, PRF-5, PRF-6
Needs from owner: none

## Problem

Counters, tablets and kitchen screens must share one set of records at the branch, even when the internet is down.

## What to build

- Site node program with a versioned HTTP API and an OpenAPI file
- Live updates to screens
- Every request identified by `Authenticator` (plan 007), because the engine trusts the person and device it is told. The sign-in code is a `SecretText`, which JSON hides, so that one answer needs a writer of its own
- Structured logs with one ID per command

## Acceptance criteria

- [ ] AC-1: Every engine command and query can be reached through the API, and a test proves none is missing
- [ ] AC-2: Money is sent as text, and lists return at most 200 records a page
- [ ] AC-3: Two screens see each other's changes within 1 second. After a dropped connection they catch up
- [ ] AC-4: An item is found among 50,000 within 100 ms
- [ ] AC-5: The node is ready within 10 seconds and uses under 500 MB
- [ ] AC-6: A search of the logs after a full test day finds no PIN, password, key or full phone number

## Result

_Not started._
