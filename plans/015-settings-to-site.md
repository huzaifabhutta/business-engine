# 015 Settings from cloud to site

Status: done
Depends on: 014
Requirements: SYN-7, OPS-6
Needs from owner: none

## Problem

Prices and staff must be managed in one place, and must never be half-updated at a branch.

## What to build

- Numbered settings versions, downloaded and applied as one unit
- Support for older event versions

## Design

- **Settings** are the rows of certain tables: items, the settings of a site with its staff, and what a module names, such as the menu and the tables. PINs stay at the site.
- A business is managed **either at its site or in the cloud**, never in both. `App.Cloud --manage BUSINESS` moves it to the cloud. The database itself refuses changes on the other side, so no command can forget it.
- In the cloud, settings are changed by the same commands as at a site. PostgreSQL notes every changed row with a growing **version** for the business. Two changes at once wait for each other, so no version is ever skipped. Versions also grow with the clock, so they stay ahead after a backup was put back.
- Each answer of the cloud names the newest version. A site with an older one asks for everything after its own, and gets the rows as they are now, for the whole business and for itself.
- The site applies them in **one transaction**, with the version. The first time, and once a day, it gets all settings, which also repairs a site that is not the same.
- The site writes one event, so all screens read their data again. Rows that came from the cloud are not sent back.
- An open order keeps the price from when the item was added. More of it costs the new price, on a new line.
- **Old versions:** a sample of everything that a site sends is kept in the project for every structure. The current cloud must accept all of them.
- Not built: pages for owners in the cloud (016), PINs for all sites at once.

## Tasks

### T1 The cloud keeps numbered settings
- [x] T1.1: Each change of a business that is managed in the cloud gets a higher version, also when two are made at once
- [x] T1.2: What the site may not change any more is ignored in the cloud, and what the cloud may not change yet is refused

### T2 The site applies them as one unit
- [x] T2.1: All or nothing, without sending them back. The site refuses changes of its own

### T3 Over the internet
- [x] T3.1: A new price reaches the site and its screens. A download cut at any point leaves the old settings working

### T4 Prices of orders and old bills
- [x] T4.1: Old bills and open orders keep their prices

### T5 Every earlier version
- [x] T5.1: Samples of every structure are accepted, and a changed structure without a sample fails the check

## Acceptance criteria

- [x] AC-1: A price changed in the cloud reaches the site, and old bills do not change
- [x] AC-2: A download cut off at any point leaves the old settings working
- [x] AC-3: An open order follows a written rule when a price changes: it keeps the price from when the item was added
- [x] AC-4: Events saved from every earlier version are still accepted by the current cloud

## Result

An owner's items, prices, staff and settings can now be managed in the cloud, for all sites of a business. `App.Cloud --manage BUSINESS-ID` moves them there. The pages to change them online follow in plan 016.

**Proof**

| | |
|---|---|
| AC-1 | A price changed in the cloud is used at the site within 75 seconds of simulated time. With both real programs it took 44 s. A copy of an old bill has the same names and prices as before |
| AC-2 | The download was cut after every single byte. The old settings stayed, and selling went on. Settings that the site could not work with are refused as a whole too |
| AC-3 | An open order keeps its price. One more of the same dish costs the new price on a line of its own, also when the dish was taken off the menu for others |
| AC-4 | A sample of everything that a site sends, with a row in each of the 32 tables, is kept in the project. The cloud accepts it, also when it is already newer. A change of what is sent fails the check until a new sample is added |

27 deliberate mistakes in the code were all noticed by a test.

**Found while testing**

- Settings were first applied past the command engine. A rule of the project noticed it: there was no audit entry. It is a command of its own now, which no screen can send, not even for an owner.
- A site that changed its settings before it heard of the move would have kept them for ever. The first version of the cloud is now far above every version of a site.
- After a start that failed, the database stayed open, so Windows would not have let anyone move or restore it. This is fixed, inside the commit of T3.
- The quick tests of storage came close to their limit of 30 s. They need a quarter less time now, with the same tests.

**Decisions**

- A business is managed either at its site or in the cloud. The databases refuse changes on the other side.
- `ReceiveSettings` is the third command that asks for no person, after setting up a site and asking for a device. Its audit entry names nobody.
- PINs, devices and customers stay at the site.

**Known limits**

- Nothing was released yet, and what a site sends has not changed since it could first send. So there is one sample so far.
- What a site changed but did not send before the move is lost. The move should happen while the site is connected.
- If a site refuses its settings, for example because its program is too old, it tries again every five minutes at most, and also sends its records only that often.
- Changed staff names appear on a tablet after the next sign-in. Permissions count at once.
- The new Urdu text was not checked by a native reader.
