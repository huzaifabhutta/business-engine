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

- [x] AC-1: Update logic is tested: outside business hours, with a backup first
- [x] AC-2: An unsigned or changed update is refused
- [x] AC-3: An update that fails to start returns to the old version with data intact
- [x] AC-4: A new version can be limited to chosen sites
- [x] AC-5: One `Setup.exe`, built on this Mac, holds everything: program, service, shortcuts and the permission in the firewall
- [x] AC-6: On a new computer, an owner sets up the restaurant on the screen, and can sign in afterwards
- [x] AC-7: The control panel shows whether the system runs, its devices, printers and last backup, and starts and stops it
- [x] AC-8: Sharing over Wi-Fi is off at first. Only a manager switches it, while the program runs. Another device then opens the shown address, and cannot any more after it is switched off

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
- [x] T9.1: One command builds the file for x64 and ARM64, and its content is checked
- [x] T9.2: Removing the program keeps the records

## Result

A customer opens one file, `Setup.exe`. It installs the program, the Windows service, the firewall rule and the shortcuts, and then a new owner sets up the restaurant on the screen. The control panel (F10) shows whether everything runs, and shares it over Wi-Fi with a QR code for tablets and phones. New versions arrive signed from our cloud, first at a few sites, and install at night after a backup. If one does not start, the old one is back with every record. **Everything was built and checked on this Mac, but no `Setup.exe` has ever been opened on Windows** (plan 022).

| Criterion | Test |
|---|---|
| AC-1 | `The_night_is_quiet_when_nobody_works_and_every_order_is_paid`, `It_waits_until_the_night_and_makes_a_backup_first`, `Without_a_backup_nothing_is_installed`, `An_open_order_is_never_interrupted` |
| AC-2 | `Nothing_is_accepted_from_anybody_else`, `Whatever_is_changed_afterwards_is_noticed`, `What_is_not_signed_by_us_is_never_started_and_not_downloaded_again` |
| AC-3 | `A_version_that_does_not_start_goes_back_with_every_record_and_is_not_tried_again`, `After_a_power_cut_in_the_middle_everything_is_as_before_and_the_update_is_tried_again` |
| AC-4 | `A_version_goes_to_chosen_sites_then_to_all_and_can_be_taken_back`, `A_site_gets_what_it_is_offered_and_forgets_what_is_taken_back` |
| AC-5 | `tools/build_setup.sh`, part of `check.sh --full`, reads the finished files. `tools/test_setup.py` proves that this check notices each missing part |
| AC-6 | `An_owner_sets_up_a_new_computer_and_is_signed_in`, `A_lost_answer_never_makes_a_second_business` |
| AC-7 | `Staff_see_that_it_runs_and_nothing_that_only_managers_may_change`, `The_system_is_stopped_and_started_while_nobody_is_signed_in`, `A_service_is_switched_and_what_Windows_refuses_is_said` |
| AC-8 | `Other_devices_connect_only_while_a_manager_shares_the_program`, `A_manager_shares_over_Wi_Fi_and_lets_a_tablet_in` |

Checked by hand: OPS-7, by reading the steps in `docs/RELEASING.md` against the tests of AC-4.

**Changed on the way**

- Criterion T7.3 was added: an app that is open during an update would otherwise go on with the old version for days.
- An update is also possible just after the computer was switched on, because many shops switch it off at night.
- A download that is too long by accident was asked for again and again. A test found that, and it is repaired.
- Three tests failed now and then when the whole check kept the computer busy. One measures waiting time and now runs alone, like the other speed tests. The other two got more room between their steps. No limit was changed.
- The first check of a finished `Setup.exe` found the folder name of the developer's Mac inside the launcher. It is no longer there.

**Not proven, and for the owner to decide**

- Never tried on Windows: `Setup.exe`, the service and its few rights, the firewall, printing from the service, updates and removing the program. Expect mistakes there.
- The key for updates does not exist yet. The owner makes it once and keeps it in two places. Whoever has it can install programs at every customer, and if it is lost, no installed program accepts updates.
- Programs are signed with a certificate for tests. Until one is bought, Windows warns people who open a downloaded `Setup.exe`.
- The windows of `Setup.exe` are only in English.
- A new restaurant starts in test mode, and every bill says so, until its taxes are confirmed (plan 023).
- An update is about 120 MB, which matters on a mobile connection.
- An order that is forgotten and stays open holds back updates.
- The launcher itself is only updated with a new `Setup.exe`.
- When the router gives the main computer another address, tablets have to open the new one.
