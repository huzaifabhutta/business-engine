# 010 Site node and web API

Status: doing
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

## Design

- `App.Web` is the API, for site and cloud alike. `App.Site` is the site node: a library class that the Windows app can start, and a program that can run as a Windows service.
- One address for each command and query: `POST /v1/commands/CompleteSale`, `POST /v1/queries/FindItems`. The list comes from the engine's own handlers, so none can be forgotten.
- Headers say who asks. `Authenticator` proves it on every request. Setting up a site is only possible on the computer itself.
- A refusal has a fixed code. A fault shows no details to the caller.
- A list of more than 200 is kept for 2 minutes and handed out in pages, so that all pages show the same moment.
- Live updates: a stream of event numbers and types, without content. Screens then ask for what they need. After a break they continue from the last number.
- The engine now refuses to save a change without an event, as it already does without an audit entry. Tickets, items, settings, devices and modules had none.
- The API file is written by .NET's own schema exporter and compared by a test. No package needed.
- Logs are lines of JSON, written by about 150 lines of our own instead of a package. Request content is never logged, and long numbers are hidden.
- One new package: `Microsoft.Extensions.Hosting.WindowsServices` (Microsoft, MIT), because .NET itself cannot run as a Windows service.

## Tasks

### T1 Engine
- [x] T1.1: Every change has an event, and the engine refuses one without
- [x] T1.2: Screens can find items, open orders, waiting tickets and changes

### T2 API
- [ ] T2.1: Every command and query, also those of modules, has an address and is in the API file
- [ ] T2.2: Nothing works without the right device, person and permission
- [ ] T2.3: Money is text, lists come in pages of 200, and refusals have a code

### T3 Live updates
- [ ] T3.1: Two screens see each other's changes within a second, and catch up after a break
- [ ] T3.2: A stream ends when the person signs out or the device is blocked

### T4 Site node
- [ ] T4.1: The node starts inside another program and as its own program, and keeps its ID
- [ ] T4.2: Logs carry the command ID, contain no secrets, and are deleted after 30 days or 500 MB

### T5 Speed
- [ ] T5.1: Finding an item, starting and memory meet their limits

## Acceptance criteria

- [ ] AC-1: Every engine command and query can be reached through the API, and a test proves none is missing
- [ ] AC-2: Money is sent as text, and lists return at most 200 records a page
- [ ] AC-3: Two screens see each other's changes within 1 second. After a dropped connection they catch up
- [ ] AC-4: An item is found among 50,000 within 100 ms
- [ ] AC-5: The node is ready within 10 seconds and uses under 500 MB
- [ ] AC-6: A search of the logs after a full test day finds no PIN, password, key or full phone number

## Result

_Not started._
