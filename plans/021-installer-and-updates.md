# 021 Installer and updates

Status: doing
Depends on: 020
Requirements: OPS-4, OPS-5, OPS-7
Needs from owner: none

## Problem

With hundreds of customers, nobody can visit each shop to install or update the program.

## What to build

- Installer, signed updates and automatic return to the old version
- Gradual release to a few sites first
- One `Setup.exe` for everything, and a first start that sets up the restaurant
- A control panel on the main computer: whether it runs, start and stop, sharing over Wi-Fi with an address and a QR code, devices, printers and the last backup

**Not in this plan:** buying the signing certificate. A test certificate is used until then.

## Acceptance criteria

- [ ] AC-1: Update logic is tested: outside business hours, with a backup first
- [ ] AC-2: An unsigned or changed update is refused
- [ ] AC-3: An update that fails to start returns to the old version with data intact
- [ ] AC-4: A new version can be limited to chosen sites
- [ ] AC-5: One `Setup.exe`, built on this Mac, holds everything: program, service, shortcuts and the permission in the firewall
- [ ] AC-6: On a new computer, an owner sets up the restaurant on the screen, and can sign in afterwards
- [ ] AC-7: The control panel shows whether the system runs, its devices, printers and last backup, and starts and stops it
- [ ] AC-8: Sharing over Wi-Fi is off at first. Only a manager switches it, while the program runs. Another device then opens the shown address, and cannot any more after it is switched off

## Design

- **On the disk**: `Program Files/Business Engine` holds the launcher and `versions/1.2.0/`, one folder for each version. The data stays in `ProgramData`. So an update never overwrites a program that works.
- **`App.Launcher`** (new, small, only changed by the installer) is the Windows service. It runs the site of the current version as its child, starts it again after a crash, and exchanges versions. Without `--service`, it opens the app of the current version, so shortcuts never change.
- **`App.Updates`** (new library, no Windows features, knows nothing of the engine): signed packages, the folders of versions, and the exchange. Everything that decides is here and is tested on this Mac.
- **Package**: a zip, and beside it a small signed text with version, kind of computer, size and SHA-256. Signed with ECDSA P-256 from .NET. The launcher holds the public key, and checks again itself before it unpacks. The private key stays with the owner and is never in the repository.
- **Update**: the site downloads, waits for a quiet time, makes a backup and ends with a special code. The launcher keeps a copy of the database, unpacks, and lets the new version **try to start** without network, printers, tax or cloud. Only if that succeeds, it becomes the current one. Otherwise the copy of the database goes back. Nobody can sell during the trial, so nothing is lost.
- **Quiet time**: no open order, and nothing was changed for 30 minutes, between 3 and 7 in the morning. Or at the start of the computer, before anybody works, if there is no open order.
- **Gradual release**: a folder of the cloud holds the packages and a list of who gets which version. The site asks with its own key.
- **Sharing over Wi-Fi**: a setting in the data folder of the computer, like the printers. The main computer always keeps its own private address. Sharing opens a second one beside it, or closes it, so nothing starts again and the counter never notices. It follows the router when that gives out another address.
- **Control panel and first start** are screens of `App.Desk`. `ISiteControl` is the outside boundary to the Windows service.
- **`Setup.exe`**: made with NSIS (zlib licence), because it runs on a Mac and makes one file with an uninstaller. It is only a script that copies files, and asks Windows to register the service, the firewall rule and shortcuts.
- **Not built**: buying a certificate, updates of the launcher itself (the installer does that), and a screen for going live with real taxes. A new restaurant starts in test mode, because no rate is confirmed yet (plan 023).

## Tasks

### T1 First start
- [x] T1.1: On a computer without a restaurant, the owner enters its name, address, tax area and their PIN, and is signed in with it afterwards
- [x] T1.2: Wrong entries are explained before anything is saved, and a lost answer never makes two restaurants
- [x] T1.3: Another computer cannot set up the site

### T2 Sharing over Wi-Fi
- [x] T2.1: A manager switches it on and off while the program runs. Another device can connect only while it is on
- [x] T2.2: The choice stays after a restart. If the address cannot be used, the main computer still works

### T3 Control panel
- [x] T3.1: It shows whether the system runs, the address with a QR code, devices, printers, the last backup and the version, also in Urdu
- [x] T3.2: The system can be started and stopped, also while nobody is signed in

### T4 Launcher
- [x] T4.1: It runs the site of the current version, starts it again after a crash, and ends it cleanly
- [x] T4.2: It opens the app of the current version

### T5 Signed packages
- [x] T5.1: A package is made and signed with one command, and only an unchanged one with the right signature is accepted
- [x] T5.2: An older version, another kind of computer and a path that leaves the folder are refused

### T6 Exchange of versions
- [x] T6.1: A version that starts becomes the current one, and the one before stays on the disk
- [x] T6.2: A version that fails, hangs or is cut off by a power cut goes back, with every record as before
- [x] T6.3: A version that failed is not tried again

### T7 The right moment
- [x] T7.1: An update waits for a quiet time and never interrupts open orders
- [x] T7.2: A backup is made first. Without one, nothing is installed
- [x] T7.3: An app that is still open changes to the new version by itself, as soon as nobody is signed in

### T8 Gradual release
- [x] T8.1: Support offers a version to chosen sites, then to all, and can take it back
- [x] T8.2: A site downloads only what it is offered, and goes on after a broken connection

### T9 Setup.exe
- [ ] T9.1: One command builds the file for x64 and ARM64, and its content is checked
- [ ] T9.2: Removing the program keeps the records

## Result

_Not started._
