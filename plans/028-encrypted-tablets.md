# 028 Encrypted tablet connections

Status: doing
Depends on: 020
Requirements: SEC-7
Needs from owner: none

## Problem

Tablets open the pages of the main computer without encryption. Whoever is in the same Wi-Fi and knows how can read PINs and orders. This must end before a paying shop uses tablets.

## What to build

- The way that was chosen in `docs/decisions/tablet-connections.md`: the shop has its own certificate authority, and each tablet installs it once
- A page that leads through this step, in English and Urdu

**Not in this plan:** trying it on real Android tablets and iPads (plan 025, before the first shop uses them).

## Acceptance criteria

- [ ] AC-1: After a tablet has the certificate, everything between it and the main computer is encrypted, without internet
- [ ] AC-2: The authority can only vouch for private addresses, and its key never leaves the main computer
- [ ] AC-3: Certificates renew themselves, also when the address of the computer changes, and tablets notice nothing
- [ ] AC-4: Without encryption, other devices only get the page that offers the certificate

## Design

- **`SiteAuthority`** (`App.Site/Sharing/Encryption`): the shop's own certificate authority. It makes its key at the first use, and is limited to the private address ranges, this computer itself, and names that end in `.local`. That cannot be added later without a new step on each tablet, so it is decided now. Everything else is out of its reach, also if its key is stolen.
- **Kept** in one file of the data folder through `SecretFiles`, so on Windows it is encrypted for this computer. It is not in backups. A computer that takes the place of a broken one makes its own, and each tablet then does the step again.
- **`SiteCertificate`**: what the main computer shows to tablets. It is only in memory, and is made anew at each start, when the addresses change, and long before it runs out. It is looked at with each new connection, so there is no timer that could fail.
- **Two doors for each address of the building** in `SiteSharing`: the encrypted one (port 5443) has all pages and the API. The open one (5080, as before) has nothing but the page that offers the certificate. For another port, the distance stays the same.
- **The counter** keeps its own address without encryption, because nothing leaves the computer there. An address for everyone at the start, such as `http://0.0.0.0:5080`, now only means "share from the start".
- **The page** shows the steps for Android, iPad and Windows, and the fingerprint. The same one stands on the main computer. It moves on by itself as soon as the tablet trusts the certificate.
- **Not built**: a name instead of an address, QR codes for the certificate, blocking a stolen authority. Nothing here asks the internet.

## Tasks

### T1 The authority
- [x] T1.1: What it signs is trusted for private addresses by whoever trusts it, and for nothing else
- [x] T1.2: It stays the same after a new start, is kept like all secrets, and is made anew if the file came from another computer

### T2 Two doors
- [ ] T2.1: Another device gets pages, API and news only over the encrypted address. The open one has only the offer
- [ ] T2.2: The certificate is renewed while the program runs, by time and with a new address, and a device that trusts the authority notices nothing
- [ ] T2.3: An address for everyone at the start opens nothing unencrypted either

### T3 The page for tablets
- [ ] T3.1: In English and Urdu, it leads through the steps for the kind of device, and moves on by itself once the certificate is trusted
- [ ] T3.2: The fingerprint on it is the one that a manager sees on the main computer, in the browser and in the Windows app

### T4 Around it
- [ ] T4.1: The setup lets both ports through, the Windows app on a second computer works over the encrypted address, and the instructions are right

## Result

_Not started._
