# Engine Specification

Version 0.5, draft of 28 December 2026. Working name: **Engine**.

## 1. Purpose

One engine holds the rules every business shares: items, billing, tax, payments, stock, staff and the daily closing. It is **domain-free**: restaurants, pharmacies, clothing shops, online stores and delivery fleets are all modules on top of it, and a new one can be added without changing the engine. The Windows app and the cloud server run the same engine code, so a bill is calculated the same way everywhere.

**Agreed basics**

| | |
|---|---|
| Customer | Businesses in Punjab with 1–10 branches |
| Business types | Restaurants first, then pharmacies, marts and clothing |
| Later additions | Online stores, delivery fleets, online ordering |
| Main promise | Every night the owner sees what was sold, what was received and what is missing |
| Technology | C# on .NET 10: Windows app at the site, server in the cloud |

**Principles**

1. Selling never depends on the internet.
2. Completed sales are never edited or deleted. Mistakes are corrected with a new record.
3. Each kind of data has one owner, so two copies can never disagree about who is right.
4. The engine is domain-free. It does not know what a table, a medicine batch, a shirt size or a delivery rider is.
5. A missing tax rate is an error. The engine never guesses.

## 2. Where the engine runs

```
 Station, tablet and other screens       Online store, apps
              |  local network (HTTP)          |
        SITE NODE    (engine + SQLite)         |  internet
        sells offline                          |
              |  internet, when available      |
          CLOUD NODE (engine + PostgreSQL) ----+
          all sites, online orders, reports
```

- **Site node:** one Windows PC per site, normally the main station. It is the only place where that site's sales are recorded.
- **Other devices** at the site are screens. They send commands to the site node and keep no records of their own.
- **Single-station site:** the Windows app and the site node are the same program. No separate server is installed.
- **Online-only business:** its site node runs in the cloud instead of on a PC. The rules are the same.
- **Cloud node:** receives a copy of every site's records, manages items, prices, staff and settings, and produces the owner's reports.

**Known limit of version 1:** if the site PC fails, that site cannot bill until another PC takes over (section 8.4).

## 3. Code structure

| Folder in `src` | Contains | May name a kind of business |
|---|---|---|
| `Engine.*` | The engine | No |
| `Shared` | Pages, building blocks, API, printing and updates for every application | No |
| `Businesses` | One folder for each kind of business, and what makes programs of them (3.1) | Yes |
| `Features` | What several kinds of business can switch on, such as orders from guests | No |
| `Connectors` | One for each tax authority | No |
| `Apps` | What is started: the site, the cloud, the Windows app, and the tools that install and publish them | No |

| Library | Contains | May depend on |
|---|---|---|
| `Engine.Core` | All rules and calculations. No database, network or clock access | Nothing |
| `Engine.Contracts` | Commands, events and module interfaces | Nothing |
| `Engine.Runtime` | Carries out commands, builds receipts, runs reports. Says what storage must do, but not how | Core, Contracts |
| `Engine.Storage` | Saving and loading, for SQLite and PostgreSQL | Runtime, Core, Contracts |
| `Engine.Tax` | One tax connector per authority | Core, Contracts |
| `Engine.Sync` | Site-to-cloud exchange | Storage, Contracts |
| `Modules.Restaurant`, `Modules.Delivery`, ... | One library per business type, sales channel or service, with its pages for browsers | Contracts |
| `App.Web` | The API, the same for site and cloud, and live updates | Runtime, Core, Contracts |
| `App.Screens` | The pages for browsers. They use only the API, like any other device | Nothing |
| `App.Printing` | Draws receipts and jobs for each paper size, and speaks the language of the printers | Contracts |
| `App.Site` | The site node: a class for the Windows app to start, and a program or Windows service. | Everything above |
| `App.DemoKit` | What a demonstration of any business needs: a clock that moves, and days that are played | Engine.Contracts |
| `App.Shipped` | The kinds of business that are in the program, each with its module and its demonstration. The build writes the list from the folders of the kinds | Modules.\*, Demo.\* |
| `Screens.Shipped` | The same list for the screens of the Windows app | Screens.\* |
| `App.Desk` | The app for the main computer without its window: every screen, key and rule, so it is tested on any computer. It uses only the API, like a tablet. A kind of business fills its places (`DeskBusiness`) | App.Site and below |
| `Screens.Restaurant`, `Demo.Restaurant` | One kind of business: its screens in the Windows app, and an invented one to show | App.Desk, App.DemoKit, its module |
| `App.Windows`, `App.Cloud` | Screens, printing, charts, PDF and Excel files, start-up | Everything above |
| `App.Admin` | What our own team uses, on the server (3.2) | App.Cloud |

An automated test fails the build if `Engine.*` refers to `Modules.*`, if one module refers to another, or if a domain word such as *kitchen*, *medicine* or *rider* appears in engine code.

### 3.1 Editions

An **edition** is the program for one kind of business. A customer gets only the rules, screens, pages, words and demonstration of that kind.

- **One place:** `src/Businesses/KIND/Edition.props` names the product, the files and folders, the first port and the features. Beside it are `Modules.KIND`, `Screens.KIND`, `Demo.KIND` and the icon. The build finds a new kind by its folder. Nothing else lists the kinds.
- **One setting:** `-p:Edition=KIND`. What belongs to others is not referred to, so it never reaches the program. Without the setting, all kinds are inside, as the online service needs it.
- **Apart on one computer:** each edition has its own name, icon, folders, service, records and ports. An installed program is only found again by its names, so they never change.
- **Updates** name their program. Another one refuses them, and the online service offers each site only its own. A package that names none is for the first edition.
- **Licence keys:** our team selects the kind of business. The key works only in the right program, and a wrong one does not use it up.
- **An edition is a kind of business, never one customer or one part.** Each is built, checked, signed and offered separately. Parts such as orders by QR code are switched on in the settings.

The full check builds every edition and looks into the finished files. A tiny kind in `tests/Kinds`, which no customer gets, proves that this check finds what does not belong.

### 3.2 The program of our team

`App.Admin` runs beside the online service, at an address of its own. It is in no edition and in no setup file. **Our team manages the licence and the system, and the owner manages the business.**

| | Admin | Support |
|---|---|---|
| See businesses, sites, versions and what is wrong | Yes | Yes |
| Make a licence key that replaces a computer | Yes | Yes |
| Add businesses and sites, record payments, stop licences | Yes | No |
| Invite owners, offer updates, manage the team | Yes | No |

- **Never there:** sales, invoices, customers, PINs and passwords. Reports need the code of the owner, as before.
- **Two accounts of the database.** The tables of our team belong to the owner of the database, and the online service has no right to them.
- **Payments** are never changed or deleted. A mistake is corrected with another entry, and the newest one says until when all sites of the business are paid.
- **Every action** is kept with the name of the person. What changes a business is also in the activity log of its owner.
- **Signing in** needs a password and a code from an authenticator app, and lasts 12 hours. Five wrong tries lock the name for 15 minutes.

## 4. Shared data

| Record | Main fields | Owner |
|---|---|---|
| Business, Site, Device | Name, tax registration, address, business-day start | Cloud |
| User, Role | Name, PIN or password hash, permissions | Cloud |
| Item, Variant, Price | Code, name, unit, tax category, attributes, price, price includes tax or not | Cloud |
| Contact | Name, phone, addresses, balance | Cloud. A site can add one offline |
| Tax rule | Authority, category, payment kind, rate, start date | Cloud |
| Order | Channel, lines, fulfilment, advance payments, status | One node at a time (section 6.1) |
| Fulfilment | Method, address, status, who is holding the goods | Same as its order |
| Sale | Lines, discounts, tax, total. Never changes | Site |
| Payment | Sale, method, amount, reference | Site |
| Credit note | Original sale, lines returned, reason | Site |
| Stock movement | Item, variant, stock tag, stock location, quantity in or out, reason | Site |
| Cash movement | Cash holder, opening float, paid in, paid out, reason | Site |
| Closing | Expected, counted, difference, who closed | Site |
| Receipt issue | Sale or credit note, copy number, paper or digital, who, when | Where it happened |
| Job | Destination, lines, printed or waiting | Site |
| Settlement | Money received from a bank, wallet or card company | Cloud |
| Audit entry | Who, what, when, before and after | Where it happened |

**Common rules**

- **IDs** are UUID version 7, created where the record is made, so no connection is needed to get one.
- **Invoice numbers** are for people and tax authorities: `SITE-STATION-000123`. They run without gaps per station and are at most 50 characters, the limit in the Punjab and KP documents.
- **Money** is `decimal` in rupees with 2 decimal places. Floating-point numbers are not allowed.
- **Quantity** is `decimal` with 3 places, so 0.250 kg works.
- **Time** is stored in UTC and shown in Pakistan time.
- **Business date** is separate from the calendar date. It changes at a set hour, 5:00 am by default, so a 1:00 am bill counts towards the previous evening.

### 4.1 General building blocks

These keep the engine domain-free. Each one is a plain concept that every business type fills with its own meaning.

| Building block | What the engine knows | Restaurant | Pharmacy | Clothing | Online or delivery |
|---|---|---|---|---|---|
| **Variant** | A sellable version of an item, with its own code, price and stock | Half, full | Strip, box | Medium, blue | - |
| **Stock tag** | A label that separates stock of the same item | - | Batch number | - | - |
| **Attribute** | A named value, stored but never interpreted | Spicy level | Prescription needed | Fabric, season | Web description |
| **Stock location** | A place that holds stock | Store room | Shelf, fridge | Shop, warehouse | Warehouse |
| **Channel** | Where the order came from | Counter, dine-in | Counter | Counter | Website, app, marketplace |
| **Fulfilment** | How goods reach the customer | Immediate | Immediate | Immediate, pickup | Pickup, delivery |
| **Cash holder** | A person or drawer responsible for cash | Till | Till | Till | Rider, courier company |

A module defines its own attributes, such as `fabric`, and their allowed values. The engine saves, syncs and returns them, but no engine rule may depend on one.

**Services** without stock, such as a haircut or an alteration, are items with stock tracking switched off.

### 4.2 Names and labels

The engine uses only these neutral names, in code, data and this document:

| Name | Means |
|---|---|
| **Item** | Anything sold: a dish, a medicine, a shirt, a service |
| **Site** | A place or unit that sells: a branch, a warehouse, an online-only store |
| **Station** | Where a sale is entered: a counter, a tablet, a website |
| **Operator** | The person entering the sale |
| **Contact** | A person or company we deal with. Customers now, suppliers and couriers later |
| **Stock tag** | A label that separates stock of the same item, such as a batch number |
| **Stock location** | Where stock is kept inside a site |
| **Tax connector** | The part that talks to one tax authority |

**Users never see these names.** Each module supplies the words for its screens and receipts:

| Engine name | Restaurant | Pharmacy | Clothing |
|---|---|---|---|
| Item | Dish | Medicine | Article |
| Station | Counter | Counter | Till |
| Operator | Cashier | Pharmacist | Salesperson |
| Stock tag | - | Batch no. | - |

Labels are stored per language, so Urdu screens need only a second set of words. If several modules are active, the domain module's label is used. If no label exists, the engine's own name is shown.

## 5. Calculating a bill

### 5.1 Steps

1. Line amount = quantity x price, rounded.
2. Subtract the line's own discount.
3. Share any whole-bill discount across lines in proportion to their amounts, so the shares add up exactly.
4. Find each line's tax rate from its category, the authority, the payment kind and the date.
5. Calculate tax per line, rounded, then add the lines up.

Rounding is always to 2 places, with halves rounded away from zero. The bill total is the sum of its lines, never calculated separately.

### 5.2 Rules that differ

| Setting | Options | Why |
|---|---|---|
| Discount basis | Tax after discount, or before discount | Punjab's sample figures tax the discounted amount. Sindh's document taxes the full amount, then subtracts the discount |
| Price type | Excludes tax, or includes tax | Restaurants usually add tax. Shops usually show the final price |
| Payment effect | Rate depends on payment, or not | Restaurant tax is lower for card, wallet and QR payments |
| Mixed payment | Cash rate for the whole bill | Cautious default. **To confirm with a tax adviser** |

Because the rate can depend on payment, the operator chooses the payment kind **before** the final total is shown. The screen may show both totals. No unpaid bill that is not a tax invoice is printed in Punjab. Where customers expect the bill before they pay, the tax invoice itself comes first (section 6.2).

### 5.3 Worked examples

These become the first automated tests. Order: 1 karahi at 1,800 and 4 naan at 50, with 100 off the whole bill.

| Case | Before tax | Tax | Customer pays |
|---|---|---|---|
| Punjab, cash, 16% | 1,900.00 | 304.00 | 2,204.00 |
| Punjab, card, 8% | 1,900.00 | 152.00 | 2,052.00 |
| Sindh, cash, 15%, tax before discount | 1,900.00 | 300.00 | 2,200.00 |

| Case | Result |
|---|---|
| Shop item priced 118 including 18% tax | 100.00 + 18.00 tax |
| 100 off three items of 100 each | 33.33, 33.34 and 33.33 |

## 6. Sales, payments and corrections

```
Order (open) --> Sale (completed) --> tax number received
     |                  |
 cancelled          credit note (full or part)
```

A counter sale goes through the same steps in one action.

- An unpaid order can be joined with another one, or split into two. The prices stay, and nothing is lost or added.
- The total is known **for each way of paying** before the customer chooses one, because the tax rate can depend on it.
- Completing a sale saves the sale, payments, stock movements and outgoing events in **one database transaction**. Either all are saved or none.
- An order can take **advance payments** before it becomes a sale. They are counted as money held for the customer until then.
- **The invoice can come before the money**, as in most restaurants. It is a complete sale with a number, and goes to the tax authority at once. Its order stays open and cannot be changed. Nobody counts the money until someone notes that it was received, on the day when that happens.
- If the customer then pays another way and the tax differs, a credit note cancels the first invoice and a correct one takes its place, in the same transaction. An invoice that nobody paid can also be cancelled with a reason. The owner sees both. The closing of the day names every invoice that is still unpaid. **To confirm with a tax adviser**
- Payments, including advances, must equal the sale total. Selling on credit is a payment method that creates a customer balance.
- A return creates a credit note linked to the original. It can never exceed what was sold, minus earlier returns.
- Cancelling an item after work on it has started needs a reason and is recorded. A module decides when work has started.
- There is no delete function for sales, for any user, including us.

### 6.1 Orders that start somewhere else

An online order begins in the cloud, but the site must prepare it. To keep one owner at a time, the order is **handed over**:

1. The cloud creates the order and owns it. Status: *requested*.
2. The site accepts it and becomes the owner. From then on, only the site changes it.
3. If the site refuses, or does not answer within a set time, the cloud keeps the order and offers another site or a cancellation.
4. The cloud and the online store see each status change through normal syncing.

A site without internet cannot receive online orders, so the store shows it as closed for online orders after a few minutes without contact.

**Online stock is an estimate.** The last item may be sold at the counter while someone orders it online. The site confirms stock when it accepts. A safety quantity can be hidden from the online store.

**Self ordering.** A guest scans a QR code and orders from their own phone, without an app or account. It uses the same handover:

- The QR code holds a signed code for the site and the spot, such as a table. The engine stores the spot as an order attribute and gives it no meaning.
- **Staff accept the first order from a spot** before work starts, because a photo of a QR code can be used from anywhere. Accepting opens the spot until the bill is paid, and later orders from the same phones go straight through. A business can choose to accept every order.
- Prices come from the engine, never from the phone.
- If the site has no internet, the page asks the guest to call a member of staff. Staff can still take orders as usual.

### 6.2 Fulfilment

```
requested -> accepted -> ready -> handed over -> completed
     |           |          |           |
  refused    cancelled  cancelled     failed -> returned to stock, or tried again
```

The engine keeps the status, the address and **who holds the goods and the cash**. It does not know about routes, vehicles, maps or courier companies. Those belong to a delivery module.

**Cash on delivery:** when goods are handed over, the amount due is recorded against the cash holder. It clears when they hand in the money.

### 6.3 Payment methods

**Payment methods:** cash, card, Raast, wallet, bank transfer, cheque, customer credit.

### 6.4 Receipts and printing

The engine decides **what a receipt says**. The app decides **how it looks and which printer it goes to**. The same receipt can be printed on 80 mm paper, shown on a screen or sent as a PDF.

| In the engine | In the app |
|---|---|
| Business details, lines, discounts, tax, total, payments | Paper size, fonts, logo |
| Invoice number, tax number, QR content, tax status | Drawing the QR code |
| Copy number, and who issued it | Printer connection, cash drawer |

- **The sale comes first.** Printing starts after the sale is saved. If the printer fails, the sale stands and the receipt can be printed again.
- **Only completed sales and credit notes have receipts.** An order without an invoice does not. An invoice whose money is not there yet says what is to be paid, and not that it was.
- **Old receipts never change.** A receipt is built from the names, prices and rates saved with the sale. Only its tax status and tax number can be filled in later.
- **A module may add notes**, such as a table number or a batch number, but cannot change the lines or totals.

**Reprints.** A second receipt can be used to take cash twice, or to support a false refund. So:

1. The site issues the original once, on paper or digitally.
2. Every later copy is marked **Duplicate**, with its copy number, time and operator. This includes a copy printed because the paper jammed.
3. Copies sent later by the cloud are always marked Duplicate.
4. Every copy is recorded and counted in the owner's report.

**Jobs** say what is to be done at a named place, such as cooking a dish, altering a jacket or packing an order. Modules make them. They are not receipts and show no tax. The module queues a job for a named destination, and the app links each destination to a printer. If a printer is off, its jobs wait. A job that may already have printed is marked **Reprint**.

## 7. Daily closing

This is the main promise, so it belongs to the engine and works the same for every business type.

**Cash**

```
expected cash = opening float + cash sales - cash refunds + paid in - paid out
difference    = counted cash - expected cash
```

Example: 5,000 + 40,000 - 1,000 + 0 - 2,500 = **41,500 expected**. Counted 41,000, so **500 short**.

The operator enters the counted cash **before** seeing the expected amount.

Every **cash holder** is closed this way, not only the cash drawer. A rider or courier company who collected 12,000 and handed in 11,000 shows as 1,000 short.

**Other methods.** For card, Raast and each wallet, the engine compares sales with settlements:

| Status | Meaning |
|---|---|
| Matched | Received in full, or in full minus the known fee |
| Waiting | Not received yet, and still within the normal number of days |
| Missing | Normal number of days has passed |
| Unknown | Money received with no matching sale |

In version 1, settlements are entered or imported from a statement file. Matching uses the reference first, then amount and date. If more than one sale could match, a person decides.

**Report to the owner:** sales, money received by method, difference, missing payments, discounts, returns, cancellations and expenses. A closed day cannot be reopened. After the closing, everything counts towards the next business day, even on the same evening. Later corrections appear on the day they are made and point to the original day.

### 7.1 Standard reports

The engine supplies the reports every business needs:

| Report | Shows |
|---|---|
| Daily closing | Section 7, for each cash holder |
| Sales summary | Sales, returns, discounts, tax and total, by day and site |
| Sales by item | Quantity and amount for each item and variant |
| Sales by hour | Bills and total by weekday and hour, to see busy and quiet times |
| Payments by method | Cash, card, Raast, wallets, customer credit, on the day when the money was received |
| Tax | Taxable amount and tax by rate, and sales still without a tax number |
| Exceptions | Discounts, prices below the item's price, returns, cancellations, duplicate receipts, drawers opened without a sale and invoices cancelled before anyone paid, by operator and by who approved it |
| Stock | Quantity before the period, in, out and on hand |
| Unmatched money | Missing and unknown payments. Cloud only, because settlements are kept there |

**Rules**

- **One set of figures.** For the same period and sites, the sales summary, sales by item, payments and tax reports must agree exactly.
- **By business date**, not calendar date.
- **A closed day's figures do not change.** Only tax and settlement status can still move.
- **Site and cloud use the same code.** The cloud also shows when each site last synced, and marks a day as incomplete if records are missing.
- **The engine returns columns and rows.** The app turns them into tables, charts, PDF or Excel files.

Modules add their own reports in the same way, such as sales by table or medicines close to expiry. They can read sales but not change them, and they appear in the same list.

## 8. Synchronisation

### 8.1 Direction

| Data | Direction |
|---|---|
| Sales, payments, stock, closings, site audit | Site to cloud |
| Items, prices, tax rules, users, settings | Cloud to site |

Orders and their fulfilment move from cloud to site once, at handover (section 6.1), and are then copied back as they change.

Nothing is edited in both places, so there are no conflicts to merge.

### 8.2 Site to cloud

1. Every change writes an event, with the next sequence number, in the same transaction. The engine refuses to save a change without one. Signing in and out and new PINs are only in the audit log. Each site has its own numbers on each node, so businesses in the cloud never wait for each other.
2. The site sends events in order, in batches.
3. The cloud saves each event once, using its ID, and confirms the last sequence received.
4. If the connection fails, the site sends again. Repeated events have no effect.
5. If a number is missing, the cloud asks for it and does not skip ahead.

### 8.3 Cloud to site

Each change to settings has a version number. The site asks for everything after its current version and applies it as one unit. A sale keeps the names, prices and rates used at the time, so later changes never alter old bills.

### 8.4 Replacing a site PC

Support makes a licence key for the replacement, and somebody types it at the new PC. From that moment, and not before, the cloud refuses the old one. The owner chooses a new PIN, because none ever leaves a PC, and the new one downloads the site from the cloud. If it is switched off before the end, it goes on where it was. It gets a new node ID, and **the old PC is blocked from syncing**. The station keeps its code, drawer and tax registration, but the code of the new PC is added to its invoice numbers, such as `LHR-1-7KQM2-000001`, so a number can never be used twice. The same happens after restoring a backup. A PC that is already in use can get its own records back in the same way, also when they are damaged. Sales the old PC had not sent stay on that PC until recovered, and the owner is shown the time of the last sync.

### 8.5 Updates

The cloud is always updated before sites. The cloud accepts every event version ever released, because a site may be offline or not updated for months.

### 8.6 Registration and licence

**Registration:** nobody registers alone. Our team adds each business and each of its sites in its own program (3.2), and gives the owner a **licence key**. It works once, on one computer, for 7 days, and a new one ends the one before. With it, the main computer gets the IDs and names of what was entered, and a key of its own for sending records. As long as nothing was sent, a new licence key connects another computer. Afterwards only one that support made for a replacement does (8.4). Without an online service, a site is set up without a key. The owner signs in online with a link from our team, and chooses a password and a second step.

**Licence:** the online service signs a licence for one site and one computer. The computer proves itself with a key that Windows protects, so the records and the licence work on no other computer.

| Rule | Value |
|---|---|
| Free at the beginning | 30 days, from the first real sale that reaches the online service |
| Renewal | By itself, every day with internet |
| Valid | 35 days after each renewal, but never more than 7 days after the last paid day |
| Warning | From 7 days before the end |
| Testing | Needs no licence. Going live does |

After the end, no new order can be started, also not by a customer. Everything else goes on: more items on open orders, payments, returns, receipts, closing the day, invoices to the tax authority, reports and backups. One renewal makes all of it work again.

A changed licence, one of another site and a clock that was set back count as no licence. Support notes the last paid day and can stop the renewal. The owner sees each of these changes in the audit log.

## 9. Tax authority connection

Each authority has a tax connector. The engine gives it a completed sale or credit note and gets back a result.

| Status | Meaning | What happens |
|---|---|---|
| Not required | Business is not registered for this | Receipt says it is not a tax invoice |
| Pending | Not sent yet, or no connection | Sent again automatically |
| Issued | Number received | Number and QR code are printed |
| Rejected | Authority refused it | Shown to the manager with the reason |
| Uncertain | Sent, but no answer came back | **Not resent blindly**, because it could create a duplicate |

| Authority | Connection | Duplicate protection | Version 1 |
|---|---|---|---|
| Punjab (PRA) | Windows service on the site PC | None described in its document | **Yes** |
| KP (KPRA) | Windows tool, or online | Invoice number must be unique | Later |
| Sindh (SRB) | Online | Duplicate invoice is refused | Later |
| Islamabad (FBR) | Probably through a licensed integrator | To be checked | Later |
| Balochistan (BRA) | No document found | Unknown | Later |

**The queue.** A sale and its place in the queue are saved together. Invoices are sent in order, one at a time for each registration. The request is saved before it goes out, and the reply after it. A request without a reply after a restart is *Uncertain*. A return waits until its sale has a number. A return of a sale that needed no number needs none either.

**Decisions.** A rejected invoice is sent again by a manager once the cause is gone. For an uncertain one, the manager first looks it up at the authority, and then enters its number or sends it again. The program never sends it a second time by itself.

**Testing.** The settings for sending are either for testing or for real sales, and must be the same as the mode of the site. A number of the authority that was used in one mode is refused in the other. Invoices made for testing are never sent by a site that really sells.

**Connecting.** Each station has a number from the authority, and each tax category has a code. They are entered at the site, also when the cloud manages all other settings, because every site has its own. While the site is testing, a technician may do it. The program checks the form of each number, and whether the authority's service answers, without sending an invoice.

**Going live** is one step of an owner, and there is no way back. It needs numbers that were never used for testing, a code for every tax category and confirmed rates. No order or invoice may be open, and the day must have no sales yet, so that no closing adds tests to real sales.

Punjab's service runs on the site PC, so sending is always done by the **site node**, never the cloud.

Rates are data, not code. Every rate has a start date and a "confirmed by" field. A business cannot go live on an unconfirmed rate.

## 10. Modules

### 10.1 Three kinds

| Kind | Answers | Examples |
|---|---|---|
| **Domain** | What kind of business is it? | Restaurant, pharmacy, mart, clothing |
| **Channel** | Where do orders come from? | Self ordering by QR code, online store, customer app, Foodpanda, WhatsApp |
| **Service** | What else is done with an order? | Delivery fleet, courier booking, loyalty |

A business switches on the modules it needs, in any combination:

- Restaurant with its own riders = `Restaurant` + `OnlineStore` + `Delivery`
- Clothing brand with shops and a website = `Clothing` + `OnlineStore` + `CourierBooking`
- Small pharmacy = `Pharmacy`

`Delivery` is written once and works for food, medicine or clothes, because it only deals with the engine's *fulfilment*, never with the restaurant module.

### 10.2 What a module may do

- **Define attributes**, labels, permissions and screens.
- **Check an order or a sale before it is saved** and refuse with a reason.
- **Say what customers can choose from**, with variants, options and prices. Without that, a business offers its items as they are.
- **Say where an order from the internet belongs**, for example to an open order. Then a customer whom the staff accepted for that order adds to it without waiting again. The first request of everybody always waits.
- **Say which work was started**, so that nobody takes it off an order without a reason and permission.
- **See the open orders of its site**, for example before it takes away something that one of them uses.
- **React to engine events**, in the same transaction. Events that a reaction causes itself are recorded, but start no further reactions.
- **Send engine commands**, such as placing an order.
- **Store its own tables**, linked to engine records by ID, and add commands and queries for them.
- **Add notes to receipts** and queue its own jobs for printing.
- **Add reports** that read engine records.
- **Have parts**, such as fitting rooms in a clothing shop. An owner switches each one off alone. Its commands and queries are then refused, and its reports, checks, notes and reactions are left out. Its tables stay, so everything is there when it is switched on again. While something in a part is still open, it cannot be switched off.

The engine has parts too, for what not every business needs, such as sales on account. Settings name what is **off**. So settings from before mean that everything is on, and a new part starts switched on.

A module has 2 seconds each time. If it fails or takes longer, the whole command is undone. A business whose settings name a module that the program does not have is refused, because going on would skip that module's checks.

It may not change engine tables, change how a bill is calculated, or call another module. Modules affect each other only through engine records and events. Calls to outside services, such as a courier company, happen **after** the transaction, so a slow website never blocks a sale.

| Module | Owns | Uses from the engine |
|---|---|---|
| Restaurant | Tables, kitchen tickets, recipes | Order, variant, stock movement |
| Pharmacy | Batches, expiry dates, prescriptions, distributor returns | Stock tag, sale check, stock movement |
| Mart | Scale labels, shelf labels | Item, sale |
| Clothing | Size and colour grid, seasons, exchanges, alterations | Variant, attribute, credit note |
| Self ordering | QR codes, guest pages, waiting orders | Item, attribute, channel, order handover |
| Online store | Pages, pictures, cart, web address | Item, attribute, channel, order |
| Delivery | Riders, zones, routes, delivery charges setup | Fulfilment, cash holder |

### 10.3 Keeping the engine domain-free

**Adding a new business type.** It gets a folder in `src/Businesses`, which also gives it a program of its own (3.1). Before any code, fill in the table in section 4.1 for it. If every need fits, only a module is written. If something does not fit, ask whether at least two business types need it:

- **Yes:** add a general building block, with a neutral name.
- **No:** it stays in the module.

**Avoid the opposite mistake.** A building block with no real user is a guess. Only the ones in section 4.1 are planned, and each is built when its first module needs it. The exceptions are in section 13.1, because they would be hard to add once real sales exist.

### 10.4 Contracts

```csharp
namespace Engine.Contracts;

public interface ICommand<TResult>;

public sealed record CommandContext(
    Guid CommandId, Guid BusinessId, Guid SiteId, Guid DeviceId, Guid UserId, DateTimeOffset OccurredAt);

/// <summary>The only way to change anything. The same CommandId always returns the first result.</summary>
public interface IEngine
{
    Task<TResult> ExecuteAsync<TResult>(
        ICommand<TResult> command, CommandContext context, CancellationToken cancel = default);
}

public interface IQuery<TResult>;

public sealed record QueryContext(Guid BusinessId, Guid SiteId, Guid DeviceId, Guid UserId);

/// <summary>The way to ask something. It cannot change anything, never waits for a sale, and a sale never waits for it.</summary>
public interface IEngineQueries
{
    Task<TResult> AskAsync<TResult>(IQuery<TResult> query, QueryContext context, CancellationToken cancel = default);
}

public enum StaffRole { Technician, Preparer, Assistant, Operator, Manager, Owner }

public enum DeviceState { Waiting, Approved, Blocked }

/// <summary>On a display nobody signs in, and it only shows and finishes work.</summary>
public enum DeviceUse { Staff, Display }

public enum SignInStatus { SignedIn, WrongPin, Locked }

/// <summary>SecretText shows only stars wherever it is written.</summary>
public sealed record SignIn(SecretText Pin) : ICommand<SignInResult>;

public sealed record SignInResult(SignInStatus Status, SecretText? Code, DateTimeOffset? Until);

public sealed record SignOut : ICommand<bool>;

public sealed record SetPin(Guid UserId, SecretText Pin) : ICommand<bool>;

/// <summary>Everyone who works at the site or did before, so that old bills keep their names.</summary>
public sealed record ListStaffNames : IQuery<IReadOnlyList<StaffName>>;

public sealed record StaffName(Guid UserId, string Name);

public sealed record RequestDevice(string Name, SecretText Key) : ICommand<DeviceState>;

/// <summary>Without a station code, a device cannot take payments.</summary>
public sealed record ApproveDevice(Guid DeviceId, string? StationCode, DeviceUse Use = DeviceUse.Staff) : ICommand<DeviceState>;

public sealed record BlockDevice(Guid DeviceId, string Reason) : ICommand<DeviceState>;

public sealed record DeviceInfo(Guid DeviceId, string Name, string? StationCode, DeviceState State, DeviceUse Use);

public sealed record ListDevices : IQuery<IReadOnlyList<DeviceInfo>>;

public sealed record EventEnvelope(
    Guid EventId, Guid BusinessId, Guid SiteId, Guid NodeId, long Sequence,
    string Type, int Version, DateTimeOffset OccurredAt, DateOnly BusinessDate, string PayloadJson);

public enum PaymentMethod { Cash, Card, Raast, Wallet, BankTransfer, Cheque, CustomerCredit }

public sealed record SaleLine(
    Guid LineId, Guid ItemId, Guid? VariantId, string? StockTag, string Name,
    decimal Quantity, decimal UnitPrice, decimal Discount, string TaxCategory)
{
    /// <summary>What modules add to the line, such as a note or a choice.</summary>
    public IReadOnlyDictionary<string, string>? Attributes { get; init; }
}

public sealed record Payment(PaymentMethod Method, decimal Amount, string? Reference);

public enum FulfilmentMethod { Immediate, Pickup, Delivery }

public enum FulfilmentStatus { Requested, Accepted, Ready, HandedOver, Completed, Refused, Failed, Cancelled }

public sealed record Fulfilment(FulfilmentMethod Method, Guid? ContactId, string? Address, DateTimeOffset? PromisedAt);

/// <param name="Channel">Set by the module that placed the order, for example "counter" or "web".</param>
public sealed record OrderDraft(
    Guid OrderId, string Channel, IReadOnlyList<SaleLine> Lines, Fulfilment Fulfilment, IReadOnlyList<Payment> Advances,
    IReadOnlyDictionary<string, string>? Attributes = null);

public sealed record PlaceOrder(OrderDraft Order) : ICommand<Guid>;

public sealed record ChangeFulfilment(
    Guid OrderId, FulfilmentStatus Status, Guid? CashHolderId, string? Reason) : ICommand<FulfilmentStatus>;

/// <summary>Refused when someone else changed the order since version BasedOn.</summary>
public sealed record ChangeOrder(OrderDraft Order, int BasedOn) : ICommand<int>
{
    /// <summary>Needed when started work is taken off.</summary>
    public string? Reason { get; init; }
}

/// <summary>Moves everything from one unpaid order into another, completely or not at all.</summary>
public sealed record JoinOrders(Guid IntoOrderId, int IntoVersion, Guid FromOrderId, int FromVersion) : ICommand<int>;

/// <summary>A line that leaves completely keeps its ID. Otherwise the part that leaves gets the new one.</summary>
public sealed record SplitLine(Guid LineId, decimal Quantity, Guid NewLineId);

/// <summary>Moves lines or parts of them into a new order. Refused if both together would cost a paisa more or less than before.</summary>
public sealed record SplitOrder(Guid OrderId, int BasedOn, Guid NewOrderId, IReadOnlyList<SplitLine> Lines) : ICommand<int>;

public sealed record SaleDraft(
    Guid SaleId, Guid? OrderId, IReadOnlyList<SaleLine> Lines, decimal BillDiscount, IReadOnlyList<Payment> Payments)
{
    public Guid? ContactId { get; init; }
}

public sealed record CompleteSale(SaleDraft Sale) : ICommand<CompletedSale>;

public sealed record SaleTotal(decimal Discount, decimal Net, decimal Tax, decimal Total);

/// <summary>Digital applies when everything is paid by card, Raast or wallet. Otherwise Cash does.</summary>
public sealed record SalePrice(SaleTotal Cash, SaleTotal Digital)
{
    /// <summary>The discount that someone else has to approve first. Null if there is no need.</summary>
    public decimal? ApprovalNeeded { get; init; }
}

/// <summary>The totals before a sale is paid, from the same calculation that completes it.</summary>
public sealed record PriceSale(IReadOnlyList<SaleLine> Lines, decimal BillDiscount) : IQuery<SalePrice>
{
    /// <summary>The order, or the sale without one. What was approved for it needs no second approval.</summary>
    public Guid? SubjectId { get; init; }
}

/// <summary>Allows a discount above the limit before anyone pays. The operator then completes the sale alone.</summary>
public sealed record ApproveDiscount(Guid SubjectId, decimal Amount, string Reason) : ICommand<decimal>;

public sealed record CompletedSale(Guid SaleId, string InvoiceNumber, decimal Net, decimal Tax, decimal Total);

/// <summary>Makes the invoice of an order before its money is there. The payments say how the customer wants to pay.</summary>
public sealed record IssueInvoice(SaleDraft Sale) : ICommand<CompletedSale>;

/// <summary>What an unpaid invoice comes to, for each way of paying.</summary>
public sealed record PriceInvoice(Guid SaleId) : IQuery<SalePrice>;

/// <summary>Notes the money. If the tax is another one for this way of paying, a new invoice with the ID of the replacement takes its place.</summary>
public sealed record ReceiveInvoicePayment(Guid SaleId, IReadOnlyList<Payment> Payments, Guid ReplacementId) : ICommand<CompletedSale>
{
    public Guid? ContactId { get; init; }
}

/// <summary>Cancels an invoice that nobody paid. Its order can be changed again. The result is the credit note.</summary>
public sealed record CancelInvoice(Guid SaleId, string Reason) : ICommand<CompletedSale>;

/// <summary>Null for documents that were paid when they were made.</summary>
public enum InvoiceState { Due, Paid, Cancelled }

public sealed record ReturnGoods(ReturnDraft Return) : ICommand<CompletedSale>;

/// <summary>What would be paid back, from the same calculation that makes the credit note.</summary>
public sealed record PriceReturn(Guid SaleId, IReadOnlyList<ReturnLine> Lines) : IQuery<SaleTotal>;

public sealed record SaleInfoLine(Guid LineId, string Name, decimal Quantity, decimal Returned, decimal Total);

public sealed record SaleInfo(
    Guid DocumentId, DocumentKind Kind, string InvoiceNumber, DateTimeOffset CompletedAt, Guid OperatorId, Guid? OriginalDocumentId,
    IReadOnlyList<SaleInfoLine> Lines, IReadOnlyList<Payment> Payments, decimal Total)
{
    public InvoiceState? State { get; init; }
}

/// <summary>To find a bill again. Null is the open day. Earlier days need the permission for old receipts.</summary>
public sealed record ListSales(DateOnly? BusinessDate) : IQuery<IReadOnlyList<SaleInfo>>;

public sealed record MoveCash(Guid HolderId, CashMoveKind Kind, decimal Amount, string? Reason) : ICommand<DateOnly>;

/// <summary>Opens the drawer of this station without a sale. It is recorded first.</summary>
public sealed record OpenDrawer(string Reason) : ICommand<DateOnly>;

public sealed record CloseDay(DateOnly BusinessDate, IReadOnlyList<CashCount> Counts) : ICommand<DayClosing>;

public sealed record ChangeStock(
    Guid ItemId, Guid? VariantId, string? StockTag, decimal Change, string Reason, string? Location = null) : ICommand<decimal>;

public sealed record SaveContact(Guid ContactId, string Name, string? Phone) : ICommand<Guid>;

public sealed record ReceiveCustomerPayment(Guid ContactId, Payment Payment) : ICommand<decimal>;

public sealed record EngineVersionRange(int From, int To);

/// <summary>The program does not start with a module made for another engine version.</summary>
public interface IModule
{
    string Name { get; }
    int Version { get; }
    EngineVersionRange Engine { get; }
    void Register(IModuleRegistry registry);
}

public interface IModuleRow
{
    Guid Id(string column);
    string Text(string column);
    string? TextOrNull(string column);
    long Number(string column);
}

/// <summary>Only the module's own tables, inside the engine's transaction. SQL without @business is refused.</summary>
public interface IModuleTables
{
    Task<int> ExecuteAsync(string sql, CancellationToken cancel, params (string Name, object? Value)[] values);
    Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql, Func<IModuleRow, T> read, CancellationToken cancel, params (string Name, object? Value)[] values);
}

public sealed record ModuleContext(
    Guid BusinessId, Guid SiteId, Guid UserId, DateTimeOffset Time, DateOnly BusinessDate, IModuleTables Tables, IJobCollector Jobs)
{
    /// <summary>For a module that brings many items at once, such as from a file. They are saved with its own rows, or not at all.</summary>
    public required IItemBook Items { get; init; }
}

public interface IModuleCommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : notnull
{
    string Permission { get; }

    /// <summary>True for a menu or a price. Only then it can also be sent in the cloud.</summary>
    bool ChangesSettings => false;

    Task<TResult> HandleAsync(TCommand command, ModuleContext context, CancellationToken cancel);
}

public interface IModuleQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : notnull
{
    string Permission { get; }
    Task<TResult> HandleAsync(TQuery query, ModuleContext context, CancellationToken cancel);
}

public interface IModuleRegistry
{
    /// <summary>A part that a business can switch off alone, for example "shop.fitting".</summary>
    IModuleRegistry AddPart(string name);
    void AddOpenWork(IOpenWork work);
    void AddStructureStep(string name, string sql);
    void AddCommand<TCommand, TResult>(IModuleCommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult> where TResult : notnull;
    void AddQuery<TQuery, TResult>(IModuleQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult> where TResult : notnull;

    /// <summary>For customers without an account. Only the program itself can ask it.</summary>
    void AddPublicQuery<TQuery, TResult>(IPublicQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult> where TResult : notnull;
    void AddSaleCheck(ISaleCheck check);
    void AddOrderCheck(IOrderCheck check);
    void AddCatalog(ICatalogSource source);
    void AddRequestRule(IRequestRule rule);
    void AddStartedWork(IStartedWork work);
    void AddEventReaction(string eventType, IEventReaction reaction);
    void AddPermission(string name, string description, StaffRole lowestRole);
    void AddAttribute(AttributeDefinition definition);

    /// <summary>For example: AddLabel("Item", "en", "Dish").</summary>
    void AddLabel(string engineName, string language, string label);
    void AddReceiptNotes(IReceiptNoteSource source);
    void AddReport(IReport report);
    void AddFindings(IFindingSource source);
}

public enum AttributeKind { Text, Number, Date, YesNo, Choice }

/// <summary>Stored and synced by the engine, but only the module knows what it means.</summary>
public sealed record AttributeDefinition(string Name, AttributeKind Kind, IReadOnlyList<string>? Choices);

/// <summary>Returns null to allow the sale, or a reason the operator can read.</summary>
public interface ISaleCheck
{
    ValueTask<string?> CheckAsync(SaleDraft sale, ModuleContext context, CancellationToken cancel);
}

/// <summary>Like a sale check, but while the customer can still choose something else. Before is null for a new order.</summary>
public interface IOrderCheck
{
    ValueTask<string?> CheckAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel);
}

/// <summary>Says how much of each line is being worked on. Taking that off needs a reason and permission.</summary>
public interface IStartedWork
{
    ValueTask<IReadOnlyDictionary<Guid, decimal>> FindAsync(Guid orderId, ModuleContext context, CancellationToken cancel);
}

/// <summary>Runs inside the transaction that recorded the event. Throwing cancels the whole change.</summary>
public interface IEventReaction
{
    Task ReactAsync(EventEnvelope engineEvent, ModuleContext context, CancellationToken cancel);
}

public enum TaxStatus { NotRequired, Pending, Issued, Rejected, Uncertain }

public sealed record TaxResult(TaxStatus Status, string? TaxNumber, string? QrContent, string? Message);

/// <summary>All amounts are more than zero, also on a credit note. TaxDocumentLine adds the authority's code and the amounts of each line.</summary>
public sealed record TaxDocument(
    DocumentKind Kind, string InvoiceNumber, string? OriginalInvoiceNumber, DateTimeOffset CompletedAt, string Registration, bool IsTestMode,
    IReadOnlyList<TaxDocumentLine> Lines, IReadOnlyList<Payment> Payments);

/// <summary>Pending is only allowed if the authority certainly did not get the request.</summary>
public sealed record TaxReply(TaxResult Result, string? Text);

/// <summary>The engine keeps the queue, the records and the times. A connector sees no database.</summary>
public interface ITaxConnector
{
    string Authority { get; }
    string? FindGap(TaxDocument document);
    Task<bool> IsReadyAsync(CancellationToken cancel);
    string Write(TaxDocument document);
    Task<TaxReply> SendAsync(string request, CancellationToken cancel);
    TaxResult? Recognise(string taxNumber);
}

public enum DocumentKind { Sale, CreditNote }

public enum ReceiptMedium { Paper, Digital }

/// <summary>Records one more copy and returns its content. Only the first copy is the original.</summary>
public sealed record IssueReceipt(Guid DocumentId, ReceiptMedium Medium) : ICommand<Receipt>;

public sealed record ReceiptHeader(
    string BusinessName, string SiteName, string Address, string? TaxRegistration, string OperatorName);

public sealed record ReceiptLine(
    string Name, decimal Quantity, decimal UnitPrice, decimal Discount, decimal TaxRatePercent, decimal Tax, decimal Total);

public sealed record ReceiptNote(string Label, string Value);

/// <summary>Content only: no paper size, fonts or printer commands.</summary>
public sealed record Receipt(
    Guid DocumentId, DocumentKind Kind, string InvoiceNumber, DateTimeOffset CompletedAt, ReceiptHeader Header,
    IReadOnlyList<ReceiptLine> Lines, decimal Discount, decimal Net, decimal Tax, decimal Total,
    IReadOnlyList<Payment> Payments, TaxResult TaxResult, IReadOnlyList<ReceiptNote> Notes,
    int CopyNumber, DateTimeOffset IssuedAt, string IssuedBy, bool IsTestMode,
    string Language, IReadOnlyDictionary<string, string> Labels)
{
    public bool IsDuplicate => CopyNumber > 1;
}

public interface IReceiptNoteSource
{
    ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, ModuleContext context, CancellationToken cancel);
}

public sealed record JobLine(decimal? Quantity, string Text, string? Note);

/// <param name="Destination">A name chosen by the module. The app links it to a printer.</param>
public sealed record QueueJob(string Destination, string Title, IReadOnlyList<JobLine> Lines) : ICommand<Guid>;

/// <summary>For modules. The jobs are saved together with the change that caused them, or not at all.</summary>
public interface IJobCollector
{
    void Add(QueueJob job);
}

public sealed record MarkJob(Guid JobId, JobState State) : ICommand<JobState>;

public sealed record ReadClosing(DateOnly BusinessDate) : IQuery<DayClosing>;

public sealed record CashHolder(Guid HolderId, string Name, bool HasOpeningFloat);

/// <summary>An invoice that nobody has paid. A closed day keeps the list of them.</summary>
public sealed record DueInvoice(
    Guid SaleId, Guid? OrderId, string InvoiceNumber, decimal Amount, DateTimeOffset IssuedAt, Guid OperatorId, IReadOnlyList<ReceiptNote> Notes);

public sealed record OpenDay(DateOnly BusinessDate, IReadOnlyList<CashHolder> Holders, int OpenOrders)
{
    public IReadOnlyList<DueInvoice> DueInvoices { get; init; } = [];
}

/// <summary>Who has to count before the day can be closed. Never says how much is expected.</summary>
public sealed record ReadOpenDay : IQuery<OpenDay>;

public sealed record RunReport(string Name, IReadOnlyList<Guid> SiteIds, DateOnly From, DateOnly To) : IQuery<ReportTable>;

/// <summary>Person holds the ID of a member of staff, and the app shows the name. Minutes are never added up.</summary>
public enum ColumnKind { Text, Quantity, Money, Percent, Date, Person, Minutes }

public sealed record ReportColumn(string Name, ColumnKind Kind);

public sealed record ReportTable(IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows);

public sealed record ReportRequest(Guid BusinessId, IReadOnlyList<Guid> SiteIds, DateOnly From, DateOnly To);

/// <summary>Credit notes have negative quantities and amounts, so adding records up gives the net figures.</summary>
public sealed record SaleRecord(
    Guid DocumentId, DocumentKind Kind, Guid? OrderId, Guid SiteId, Guid OperatorId, DateOnly BusinessDate, DateTimeOffset CompletedAt,
    string InvoiceNumber, IReadOnlyList<SaleRecordLine> Lines, IReadOnlyList<Payment> Payments, decimal Net, decimal Tax, decimal Total)
{
    /// <summary>Can still change after the day is closed.</summary>
    public TaxStatus TaxStatus { get; init; }
}

public sealed record SaleRecordLine(
    Guid LineId, Guid ItemId, Guid? VariantId, string? StockTag, string Name, decimal Quantity,
    decimal Discount, decimal Net, decimal Tax, decimal TaxRatePercent);

/// <summary>The cash of one holder on one day. Counted is null while the day is open.</summary>
public sealed record ClosingRecord(
    Guid SiteId, DateOnly BusinessDate, Guid HolderId, string HolderName, decimal OpeningFloat, decimal Sales, decimal Refunds,
    decimal PaidIn, decimal PaidOut, decimal? Counted);

public sealed record StockRecord(
    Guid SiteId, Guid ItemId, Guid? VariantId, string? StockTag, string Location, string ItemName, string Unit, decimal Before, decimal In, decimal Out);

public enum ExceptionKind { Discount, LowerPrice, Return, Cancellation, DuplicateReceipt, DrawerOpened, InvoiceCancelled }

/// <summary>Something an owner should notice. Saved, with its event, together with the thing itself.</summary>
public sealed record ExceptionRecord(
    Guid SiteId, DateOnly BusinessDate, Guid OperatorId, string OperatorName, ExceptionKind Kind, decimal Amount, Guid SubjectId, string? Reason)
{
    /// <summary>Who allowed it, if the operator could not do it alone.</summary>
    public Guid? ApproverId { get; init; }
    public string? ApproverName { get; init; }
}

/// <summary>Money on the day when it was received or given back.</summary>
public sealed record PaymentRecord(Guid SiteId, DateOnly BusinessDate, DocumentKind Kind, PaymentMethod Method, decimal Amount);

/// <summary>Read-only, and already limited to what the user may see.</summary>
public interface IReportReader
{
    /// <summary>The module's own tables, which can only be read here.</summary>
    IModuleTables OwnTables { get; }
    IAsyncEnumerable<SaleRecord> ReadSalesAsync(ReportRequest request, CancellationToken cancel);
    Task<IReadOnlyList<PaymentRecord>> ReadPaymentsAsync(ReportRequest request, CancellationToken cancel);
    Task<IReadOnlyList<ClosingRecord>> ReadClosingsAsync(ReportRequest request, CancellationToken cancel);
    Task<IReadOnlyList<StockRecord>> ReadStockAsync(ReportRequest request, CancellationToken cancel);
    Task<IReadOnlyList<ExceptionRecord>> ReadExceptionsAsync(ReportRequest request, CancellationToken cancel);
}

/// <summary>Used by the engine's own reports and by modules.</summary>
public interface IReport
{
    string Name { get; }
    string RequiredPermission { get; }
    Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel);
}

/// <summary>The reports of the engine and of the active modules, but only those that the person may run.</summary>
public sealed record ListReports : IQuery<IReadOnlyList<ReportInfo>>;

public sealed record ReportInfo(string Name);
```

### Insights

The engine also says in a few sentences what the reports mean. It compares the last finished week, or the last 4, with as many weeks before. Each finding is a name, a figure, what it is compared with, and the report that shows more. The apps turn it into a sentence in the language of the person. Modules add sources of their own.

- **Rather nothing than something wrong.** `Yardstick` decides for the engine and all modules whether a difference is large enough and more than chance. It counts bills, not pieces.
- **Only what can be compared is compared.** Both periods have the same weekdays, and must have sales on as many days. Otherwise the answer says why nothing is compared.
- **A person is only named as someone to ask about,** and only with at least three times as many exceptions as the others for the same number of bills.

```csharp
/// <summary>To is the last day, which must be over. Null is the last day whose records are all here.</summary>
public sealed record ReadFindings(Guid SiteId, int Weeks, DateOnly? To) : IQuery<FindingList>;

public sealed record FindingList(
    DateOnly From, DateOnly To, bool IsComplete, PeriodComparison Comparison, int Bills, decimal Total, decimal? EarlierTotal,
    IReadOnlyList<Finding> Findings);

public enum PeriodComparison { Compared, TooFewSales, DaysDiffer }

public enum FindingTone { Good, Bad, Notice }

public sealed record Finding(string Name, FindingTone Tone, string? Subject, ColumnKind Kind, decimal Value, decimal? Compared, string Report);

/// <summary>The sales of both periods are counted once for all sources.</summary>
public sealed record FindingBasis(
    ReportRequest Period, PeriodFigures Figures, ReportRequest? EarlierPeriod, PeriodFigures? EarlierFigures,
    IReadOnlyDictionary<Guid, string> Items, IReadOnlyDictionary<Guid, string> People);

public interface IFindingSource
{
    string RequiredPermission { get; }
    Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel);
}
```

## 11. Security and records

| Action | Technician | Preparer | Assistant | Operator | Manager | Owner |
| --- | --- | --- | --- | --- | --- | --- |
| See what has to be prepared, report what is done and what is sold out | No | Yes | Yes | Yes | Yes | Yes |
| Take and change orders, answer customers who order themselves | No | No | Yes | Yes | Yes | Yes |
| Sell, take payment, count cash | No | No | No | Yes | Yes | Yes |
| Discount above the set limit | No | No | No | No | Yes | Yes |
| Return, or cancel after work has started | No | No | No | No | Yes | Yes |
| Cancel an invoice that nobody paid | No | No | No | Yes, recorded | Yes, recorded | Yes, recorded |
| Reprint a receipt from today | No | No | No | Yes, recorded | Yes, recorded | Yes, recorded |
| Open the drawer without a sale | No | No | No | Yes, recorded | Yes, recorded | Yes, recorded |
| Reprint an older receipt | No | No | No | No | Yes, recorded | Yes, recorded |
| Decide about invoices without a tax number | No | No | No | No | Yes, recorded | Yes, recorded |
| See reports | No | No | No | Own closing | Own site | All sites |
| Change items, prices and pictures | No | No | No | No | No | Yes |
| Change staff and settings | No | No | No | No | No | Yes |
| Delete a sale | No | No | No | No | No | No |
| Devices, displays, printers and sharing | Yes | No | No | No | Yes | Yes |
| Enter numbers and codes for the tax authority while testing | Yes | No | No | No | Yes | Yes |
| Go live, or change those numbers afterwards | No | No | No | No | No | Yes |

- The engine checks permissions, not the screen. A command or query that names no permission cannot be built.
- **For one person**, an owner gives permissions beyond the role or takes them away, and it counts from the next action. Changing settings can never be given away. Owners and technicians always have what the role says, and another role begins without exceptions.
- **Discount limit:** a setting, 10% of the full price at first. Discounts on the bill, on a line and a price below the item's price count together. Above it, a manager approves the amount for one order with their own PIN, before the customer hears the total. The sale stays that of the operator, and both names stand in the report.
- **Own closing** means the cash of the station where the operator is, and what they carried themselves.
- **Over the network:** each request proves its device with a key and its person with the code from signing in. What a request only claims never reaches the engine. A site can only be set up on its own computer.
- **Before signing in**, an approved device can read the names of the staff and the words for its screens, and nothing else.
- **Live updates** carry only the number and type of each event. A screen then asks for the content, so permissions are always checked.
- **Devices:** each asks once and is approved by a manager. A blocked one is refused at once.
- **Displays:** a manager can approve a device as a display, for example in a kitchen. It proves itself with its key alone, because nobody signs in there. It has only the permission `work.prepare`: see what has to be prepared, report what is done, and what is sold out. The records then name the display.
- **Technicians** look after the computer of a site. They sign in only there, and see no sales, amounts, customers or reports.
- **Leaving:** whoever is removed from the staff, or gets another role, is signed out at once. Their name stays known for old bills and reports.
- **Business profile and tax rates** are changed by an owner, and each change is a new version of the settings. A new rate counts from a day on, today at the earliest. Bills keep the profile and the rate they were made with. The code of a site never changes, because it is part of its invoice numbers.
- **PIN:** 4 to 8 digits. 5 wrong ones lock the person and the device for 5 minutes. A sign-in ends after 16 hours.
- Every business's data is separated in the cloud by business ID, enforced by the database as well as the code.
- Tax and bank credentials are encrypted and never sent to screens or logs.
- Card numbers are never received or stored.
- **Audit entries are chained:** each contains a fingerprint of the one before, so removing or changing one is detectable. KP law makes POS vendors liable for helping to hide sales, so this protects the business and us.
- The site database is backed up every night, as well as being copied to the cloud.

## 12. Ready when

Version 1 of the engine is finished when these pass:

1. The examples in 5.3 and 7, plus 100,000 random bills that always add up.
2. The same storage tests on SQLite and on PostgreSQL.
3. The PC is switched off during a sale 1,000 times (simulated). No half-saved sale is ever found.
4. A site sells offline for 7 days, then syncs. Cloud and site totals are identical.
5. Every sync message is sent twice and in a broken order. Totals do not change.
6. One business tries to read another's data through every API call, and always fails.
7. A sale completes on the site PC within 0.2 seconds, not counting the tax service.
8. Punjab's test mode accepts a sale and a credit note, on real Windows.
9. **Domain-free test:** a small sample clothing module, with sizes and colours, works without changing one line of the engine.
10. A receipt printed again after its item is renamed and repriced shows the original details and is marked Duplicate.
11. The standard reports agree with each other exactly over 100,000 random sales and returns, and give the same figures on site and cloud.

## 13. Not in version 1

### 13.1 Prepared now, built later

These cost little today but would be hard to add after real sales exist, so version 1 **stores the fields** without building the features:

- Variant, stock tag and stock location on every stock movement
- Channel and fulfilment on every order (always *counter* and *immediate* at first)
- Cash holder on every cash movement (always the station's cash drawer at first)
- Attributes on items

### 13.2 Left out

Online stores, delivery, online payment by guests, payroll, full accounting, loyalty points, direct bank connections, card machine connections, selling while the site PC is down, and any authority other than Punjab.

## 14. Order of work

1. `Engine.Core`: bill calculation, closing and receipt content, with tests.
2. `Engine.Storage`: sales, payments, corrections, events, receipt copies, jobs and standard reports.
3. Restaurant module, with a simple browser screen to try it on a Mac.
4. `Engine.Sync` and the cloud node.
5. Windows app, printing and the Punjab connection, in a Windows virtual machine.
6. Trial with one real restaurant.
7. Second domain module. This is the real proof that the engine is domain-free.
8. Online store and delivery modules.

Order handover and self ordering by QR code are built after the Windows app (plans 026 and 027).

## 15. Decisions still open

| Question | Who can answer | Blocks |
|---|---|---|
| Are the Punjab restaurant rates, 16% cash and 8% card, wallet or QR, correct? | Tax adviser | Going live |
| Which rate applies when a bill is paid partly in cash? | Tax adviser or PRA | Going live |
| May a receipt be given while the tax number is pending? | PRA | Printing |
| What should be done when PRA's service gives no answer? | PRA | Punjab connection |
| Must software vendors be approved by PRA? | PRA | Selling |
| Which payment mode is a wallet, Raast, a bank transfer or an unpaid bill? PRA's document only has cash, card, voucher, loyalty card, mixed and cheque. For now wallet and Raast are sent as card, the other two as cash, like their tax rates | PRA | Going live |
| Which classification code belongs to each kind of dish or service? | Tax adviser | Going live |
| How are medicines and shop goods taxed? Not researched yet | Tax adviser | Pharmacy, mart and clothing modules |
| For online orders, is the tax invoice due at payment, dispatch or delivery? | Tax adviser | Online store |
| Must the cloud server be in Pakistan? | Lawyer | Choosing a host |
| Do owners want the closing report enough to pay for it? | 10–15 owners | Everything after step 3 |

## 16. Sources

- Punjab: [PRA specification 1.2](https://e.pra.punjab.gov.pk/templates/Technical_Specification_Software_Fiscal_Device_1.2_PRA.pdf)
- KP: [KPRA guide](https://kpra.gov.pk/docs/rims.html)
- Sindh: [SRB payload rules](https://www.srb.gos.pk/srb/wp-content/uploads/2026/01/New-POS-API-Document-V1.pdf)
- Islamabad: [FBR General Order 46](https://download1.fbr.gov.pk/Docs/202612219124226709STGO46IRPolicy.pdf)
- Punjab rates and KP vendor liability: [Yousuf Adil on the 2026 Finance Acts](https://yousufadil.com/wp-content/uploads/2026/07/Comments-on-Federal-and-Provincial-Finance-Acts-2026.pdf)
