# 028 Encrypted tablet connections

Status: done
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

- [x] AC-1: After a tablet has the certificate, everything between it and the main computer is encrypted, without internet
- [x] AC-2: The authority can only vouch for private addresses, and its key never leaves the main computer
- [x] AC-3: Certificates renew themselves, also when the address of the computer changes, and tablets notice nothing
- [x] AC-4: Without encryption, other devices only get the page that offers the certificate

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
- [x] T2.1: Another device gets pages, API and news only over the encrypted address. The open one has only the offer
- [x] T2.2: The certificate is renewed while the program runs, by time and with a new address, and a device that trusts the authority notices nothing
- [x] T2.3: An address for everyone at the start opens nothing unencrypted either

### T3 The page for tablets
- [x] T3.1: In English and Urdu, it leads through the steps for the kind of device, and moves on by itself once the certificate is trusted
- [x] T3.2: The fingerprint on it is the one that a manager sees on the main computer, in the browser and in the Windows app

### T4 Around it
- [x] T4.1: The setup lets both ports through, the Windows app on a second computer works over the encrypted address, and the instructions are right

## Result

Everything that a tablet, a kitchen screen or a second computer sends to the main computer is encrypted, without internet. The shop has its own certificate authority, made when a manager first shares the program. A new tablet opens the same address as before and is led through its own steps, in English and Urdu. It goes on by itself once it trusts the certificate. Without encryption, there is nothing but this page.

| Criterion | Test |
|---|---|
| AC-1 | `Other_devices_connect_only_while_a_manager_shares_the_program`, `A_new_tablet_is_led_through_its_own_steps_and_goes_on_once_it_trusts_the_certificate`, `The_app_on_a_second_computer_explains_the_certificate_and_then_works_with_encryption` |
| AC-2 | `Not_even_a_thief_can_use_it_for_an_address_in_the_internet`, `Not_even_a_thief_can_use_it_for_a_name_in_the_internet`, `It_stays_the_same_on_its_computer_and_another_computer_makes_its_own`. OpenSSL and GnuTLS came to the same answers by hand |
| AC-3 | `The_certificate_is_renewed_while_the_program_runs_and_tablets_notice_nothing`, `It_follows_the_network_when_the_router_gives_another_address` |
| AC-4 | `Without_encryption_there_is_nothing_but_the_certificate`, `An_address_for_everyone_that_was_chosen_at_the_start_cannot_be_changed_on_the_screen` |

**Changed on the way**

- The certificates were to last a year. Browsers now allow far less for public ones, and one report shows that others were refused too. So they last 45 days in all, and renew themselves.
- `http://0.0.0.0:5080` at the start no longer opens the program itself to the network. It only means that sharing is on.
- The settings page now waits a few seconds until the new address is open, instead of looking once after half a second.
- A test offered an update in two steps, and failed now and then. The program itself was right.

**Limits**

- No real tablet was tried. The steps for Android, iPad and Windows come from documents, and their words differ between makers. In the test, Chrome was told to trust the certificate, because it cannot be installed there (plan 025).
- Nobody saw this on Windows. The certificate of the main computer is loaded in another way there, and the setup opens port 5443 (plan 022).
- When the router gives the main computer another address, the certificate fits at once. But for a browser it is a new page, so tablets have to open the new address and be approved again. A fixed address in the router avoids that.
- The first step of a tablet cannot be encrypted. Somebody in the Wi-Fi at that moment who can change what passes through could cheat, and the fingerprint does not prevent that for sure. A new tablet is best set up while no strangers are in that Wi-Fi.
- The limits of the authority only protect if the tablet checks them. This was not tried with Chrome on Android.
- After the main computer is replaced, each tablet does the step once more.
- An Urdu speaker has not read the words yet.
