# 024 Cloud hosting and automatic builds

Status: waiting
Depends on: 019
Requirements: QLT-1, SEC-6, REL-7, REL-8
Needs from owner: Choice of host and monthly budget, a lawyer's answer on keeping data in Pakistan, and a GitHub account to use

## Problem

The cloud holds every customer's sales. It needs safe hosting, tested recovery and automatic checks before real data enters.

## What to build

- Hosting setup written as files, with encrypted connections and monitoring
- Automatic builds and tests on Windows and Linux for each change
- Security review before real customers

## Acceptance criteria

- [ ] AC-1: Every change is built and tested on Windows and Linux automatically
- [ ] AC-2: The cloud database is restored to a chosen minute as a practice, with the time taken written down
- [ ] AC-3: Old and invalid encryption certificates are refused
- [ ] AC-4: Someone is warned within 5 minutes when the cloud is down
- [ ] AC-5: The security review has no serious problem left open

## Result

_Not started._
