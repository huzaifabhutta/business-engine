# Trying it on a Windows computer

You need Windows 10 or 11 (64-bit) and about 1 GB of free space. Nothing else has to be installed first.

**This was built and checked on a Mac. No version has run on a real Windows computer yet**, so your test is the first one. If something goes wrong, the last part of this page says what to send.

## 1. Download

1. On the laptop, open the [releases of this repository](https://github.com/huzaifabhutta/business-engine/releases) and sign in to GitHub. The repository is private, so without signing in you only see "404".
2. Under **Assets**, download the file that ends with **x64.exe**. Only for a laptop with an ARM processor (Snapdragon), take **arm64.exe**. *Settings > System > About > System type* says which one you have.

You can also copy the file from the Mac with a USB stick.

## 2. Install

1. Open the file. The browser or Windows may warn you, because the program has no bought certificate yet:
   - In the browser: **…** beside the download > **Keep** > **Show more** > **Keep anyway**.
   - "Windows protected your PC": **More info** > **Run anyway**.
   - "Do you want to allow this app…": **Yes**.
2. Press **Install**, wait, and press **Finish**.

It now starts together with the computer. The start menu has two new entries:

| Entry | What it is |
|---|---|
| **Business Engine Demonstration** | An invented restaurant with eight weeks of sales. Begin here |
| **Business Engine** | Your own restaurant. It is empty, and asks you to set it up |

Both can be open at the same time, and they never mix their records.

## 3. The invented restaurant

1. Open **Business Engine Demonstration**. The first start of each day makes the eight weeks, so "Starting…" can stay for a minute or two.
2. If it asks for a name for this computer, type any. It is let in by itself.
3. Choose a person. The PIN of everyone is **2468**.

| Person | Role |
|---|---|
| Ayesha | Owner |
| Hamza | Manager |
| Sana, Nadia | Cashiers |
| Imran, Adeel, Kiran | Waiters |

The window is for the counter: tables, orders, paying, receipts, cash and reports. The tables stand as you arranged them in the browser, and a colour says which one needs somebody: blue for food that is ready, red for food that is late, yellow for guests who wait to pay. Type a number to find a table, or go there with the arrows. Each button shows its key, such as **F3** for receipts. **Back Office** opens the rest in the browser at <http://127.0.0.1:5090>: the menu, employees, printers, devices, and **Insights**, which shows what improved and what declined.

## 4. Your own restaurant

Open **Business Engine**. It asks for the name, the address, the tax and your PIN, in four steps. **Use licence key** (F2) is for a branch that support added online. Leave it out for now, because no online service is running yet. It begins as a **sandbox**: the top of every page says that sales there are not real, and so does every bill and every order in the kitchen. In the browser, it is at <http://127.0.0.1:5080>.

Then open **Settings** in the browser and sign in as the owner. **Employees** is where you add people with a role and a PIN. **Business profile** is where you correct what the receipts say and set new tax rates.

Give whoever looks after the computer the role **Technician**. That person signs in only in the window of the main computer, and sees whether everything works, devices and printers, but no sales.

### Connecting to the tax authority

Open **Control panel** (F10), then **Tax** (F7). A technician, a manager or an owner can prepare it:

1. **Registration numbers:** the POS ID that PRA gave for each counter, first the ones for testing.
2. **Item codes:** one PCT code of 8 digits for each tax category, from the tax adviser.
3. **PRA program:** PRA provides it, and it must run on this computer. **Check connection** (F5) asks whether it responds, and sends no invoice.
4. **Tax rates:** an owner confirms them in the browser under **Business profile**.

When all four are done, an owner presses **Go live** (F8) and enters the POS IDs for real sales. Finish all orders and close the day before that. It cannot be undone, so do not try it out on a computer that is only for testing.

A restaurant that does not have to send its invoices to PRA goes live with **Go live without PRA** (F6) on the same page. Only the tax rates must be confirmed for it. Its receipts have no number from PRA and say that they are not a tax invoice. Ask your tax adviser first whether that is allowed for the business. It can connect to PRA later on the same page.

### The licence

This Setup file was made for tests and asks for no licence. One for customers does:

- Testing needs none. Before the restaurant goes live, the computer has to be connected to the online service once.
- With internet, the licence is renewed by itself every day. Without it, the restaurant sells for at least 30 days.
- **Control panel** (F10) > **Help** shows until when it is valid, and warns 7 days before the end.
- After the end, no new order can be started. Open orders are still finished and paid, the day is closed, and all records and reports can be read.
- It belongs to this computer. For a new computer, or after installing Windows again, support gives a new code.

### The sandbox of a live restaurant

Once the restaurant is live, new people can still practise while others sell.

1. A manager or an owner opens **Control panel** (F10) > **Help** (Ctrl H) and turns **Sandbox** on. It starts fresh with the present menu, tables, employees and devices, and without any sale. What was in the last one is set aside in the folder `test` of the data folder.
2. On every device, the page where people sign in now has a switch: **Live | Sandbox**. In the Windows app, **Ctrl T** does the same.
3. The top bar says **Sandbox** as long as a device is in it.
4. When the manager turns it off, every device in it goes back to live sales by itself, within a few seconds. A tablet that slept meanwhile needs one press on **Live** on its sign-in page, or its page opened again.

It is a server program of its own, with its own records and address (<http://127.0.0.1:5081>), and Windows serves it last. If it crashes, live sales go on, and it starts again by itself. Nothing in it reaches the tax authority, the online copy or the reports.

It prints nothing at first. **Sandbox printing**, below the switch, lets it use the printers of the branch. Each order then says **TEST · DO NOT MAKE** in both languages. The cash drawer stays closed in any case.

### The control panel and the icon beside the clock

**Control panel** (F10) says in one sentence whether everything works. If something needs attention, it says what to do, with one button for it. It opens without signing in. Each of its pages is about one thing:

- **Phones and tablets** (Ctrl D) shows the code that connects a phone, and lets it in.
- **Printers** (Ctrl P) finds, connects and tests printers. It needs a manager or a technician, and so does letting a phone in.
- **Tax** (F7) connects the branch to the tax authority.
- **Backup** (Ctrl B) shows the last backup and makes one at once. It also shows the recovery key and restores records, see below.
- **Help** (Ctrl H) is for the moment when something is wrong:
  - **Restart the system** (F8) solves most problems. Devices lose the connection for a moment and reconnect by themselves.
  - **Send a report to support** shows a report for whoever helps you, and saves it as a file. It has no sales, customers, names, PINs or keys. Read it before you send it.
  - **Stop the system** (F6) needs the PIN of a manager, because nobody can take orders until it is started again.
  - The version, the licence and the sandbox stand below, for technicians.

#### If records are lost

After the set-up, the program shows the **recovery key** once. Write it on paper and keep it away from the computer: it opens the backups on another one. **Backup** > **Recovery key** shows it again. It needs the PIN of an owner.

1. Open **Control panel** > **Backup** > **Restore records**. If the records are damaged, the program shows **Restore records** by itself. On a new computer, choose **Restore a backup** (F3) at the beginning of the set-up.
2. If the branch sends its records to the online service, choose **Online copy**, because it has the newest ones. It needs a licence key from support and the internet.
3. Otherwise choose one of the backups of this computer, or **Select a file** (F4), for example from a USB drive. A file from another computer asks for its recovery key.
4. Read how many invoices are not in the backup, and enter the PIN of an owner. The program starts again by itself, and everybody signs in again.

The records from before stay in a folder `before-…` beside the new ones. After an older backup, a branch with an online copy has to be connected again by support.

#### Connecting a printer

1. Switch the printer on. A USB printer must be installed in Windows first, often with the driver of its maker. A network printer must be in the same network as this computer.
2. Open **Control panel** > **Printers**. The search starts by itself and takes a few seconds. **Search again** (F5) repeats it.
3. Press **Connect** beside the printer. A network printer shows only its address, because it does not say its name.
4. Give it a name, choose the paper width, and switch on what it prints: order tickets, the receipts of a counter, or both.
5. **Connect and print test page**, and answer what came out. If something is wrong, the answer says what to check.

If a printer is not found, **Enter an address** (F6) takes one that you type, such as `192.168.1.50`. Most printers print it when you hold the feed button while switching them on. The search covers the addresses that differ from this computer only in their last number.

The icon beside the clock says the same in one glance: a green tick, a yellow exclamation mark, or a red cross while the system is stopped. Windows may hide it behind the small arrow. A right click offers **Open**, **Show QR code for devices** and **Restart the system**. The icon is there while the app is open.

## 5. A phone, tablet or kitchen screen

They need no installation, only the same Wi-Fi.

1. In Windows, make the Wi-Fi a **private** network: *Settings > Network & internet > Wi-Fi > properties of your network > Private network*.
2. In the app, sign in as the owner and press **F10** (control panel) > **Phones and tablets** > **Allow Wi-Fi devices**.
3. Scan the picture with the phone, or type the address below it into its browser. The phone leads you through trusting this computer. That is needed once.
4. In your own restaurant, allow the new device under **Settings** in the browser. For a screen in the kitchen, choose **Used as: Display**. Nobody needs to sign in there. The demonstration lets every device in by itself.

Each device opens the right application by itself. **Apps** changes to another one, and each has its own address, which can be saved:

| Address | For |
|---|---|
| `/pos` | the counter: orders, payments, cash drawer |
| `/waiter` | waiters: tables, takeaway and phone orders |
| `/kitchen` | the kitchen and the bar |
| `/office` | reports, menu, kitchen stations, floor plan, employees, settings |

## 6. What to test

Please try these, in the demonstration or in your own restaurant:

- [ ] It installs, and both entries of the start menu open.
- [ ] The text is sharp and nothing is cut off, in English and in Urdu.
- [ ] An order at a table, one more dish, and paying in cash with change.
- [ ] The tables stand where they stand in the browser under **Floor plan**. Move one there, and the window shows it a moment later. Walk through the room with the arrows, and change the room with **Page Down**.
- [ ] Press **Half** or **Full** on a dish to add it at once, or its name to add a note or an extra. Below the order you see what it costs in cash and by card, and a press on one of them goes to that payment.
- [ ] Take cash with the digits on the screen, and with the banknotes: each press adds one note, and **Exact amount** needs no change.
- [ ] **Print invoice** before the money, as guests expect it. The table turns yellow until you open it and note the payment. Pay another way than printed, and a new invoice comes out.
- [ ] The bar at the bottom has one line with **Tables**, **Orders** and your name. Press your name (Ctrl M) for everything else, such as receipts, the cash drawer, reports and signing out. Each key also works without it.
- [ ] A takeaway order that is paid by card, from the page **Orders** (F2), where the bill stands beside the list. While the kitchen still makes it, it stays there as **Paid**.
- [ ] Pay for a table while its food is still in the kitchen: the table stays taken, and you free it when the guests leave.
- [ ] Find that receipt again under **Receipts** (F3), and pay a part of it back. A cashier needs the PIN of a manager for it.
- [ ] Closing the day with counted cash: open the drawer under **Cash drawer**, and count each banknote with **+** and **−** or by typing. The expected amount appears only afterwards.
- [ ] With a touch screen: an order, a payment and the closing without touching the keyboard.
- [ ] A phone takes an order, and a second one shows it as the kitchen, with sound.
- [ ] The top bar says **Sandbox** on every page and every device, and a printed order says **TEST · DO NOT MAKE**.
- [ ] In a restaurant that is only for trying things out, go live without PRA, turn the sandbox on, and change between **Live** and **Sandbox** on the window and on a phone. Going live cannot be undone, so do not do this with real records.
- [ ] **Insights** makes sense to you, and each sentence opens its report.
- [ ] The control panel under **F10**: every page can be read without help. Switch off the printer and print a test page, and the first page says what is wrong and offers one button.
- [ ] The icon beside the clock: it turns yellow when the printer is off and red when the system is stopped, and each of its three choices works.
- [ ] **Help** > **Restart the system** while a phone is connected: the phone goes on by itself.
- [ ] **Help** > **Send a report to support** saves a file, and you find nothing private in it.
- [ ] After restarting the laptop, a phone can connect without anyone opening the app.
- [ ] With a receipt printer, if you have one: it appears under **Control panel** > **Printers**, **Connect** prints a test page, and then a receipt comes out, also in Urdu.
- [ ] Pull its cable: **Printers** says within a few seconds of the next print that it is not connected.
- [ ] Removing the program and installing it again: your own restaurant still has all its records.

## 7. Removing it

*Settings > Apps > Installed apps > Business Engine > Uninstall.* Your records stay in `C:\ProgramData\BusinessEngine`. Delete that folder yourself only if you do not need them any more. The invented restaurant is in `%LOCALAPPDATA%\BusinessEngine Demonstration`.

## If something goes wrong

Send a picture of the screen, what you did just before, and these files. Type the folder into the address line of the Explorer:

| Folder | What it says |
|---|---|
| `C:\ProgramData\BusinessEngine\logs` | The system of your own restaurant, and `launcher.log` about installing and starting |
| `%LOCALAPPDATA%\BusinessEngine\app\logs` | The window of your own restaurant |
| `%LOCALAPPDATA%\BusinessEngine Demonstration\logs` | The system of the invented restaurant |
| `%LOCALAPPDATA%\BusinessEngine\app-demonstration\logs` | Its window |

- **"Another program already uses …"**: another window of the same restaurant is still open, or a different program uses that port.
- **The phone cannot connect**: check that both are in the same Wi-Fi, and that Windows calls it a private network.
- **"The system is stopped"**: press **F10** > **Start the system** (F6).

## From the source code

Only for changing the program. In PowerShell:

```powershell
winget install Git.Git
winget install Microsoft.DotNet.SDK.10
winget install OpenJS.NodeJS.LTS
# Close PowerShell and open it again, then:
git clone https://github.com/huzaifabhutta/business-engine.git
cd business-engine
dotnet run --project src/Apps/App.Windows -c Release -- --demo --address http://127.0.0.1:5090
```

Without `--demo --address …`, it opens your own restaurant, and runs its system inside the window if the program is not installed. `dotnet run --project src/Apps/App.Site -c Release -- --demo` starts only the pages for the browser, at <http://127.0.0.1:5080>.

## About this Setup file

It was made for tests with `tools/build_setup.sh test`, so it never installs updates by itself. For a new version, download the new file and open it. It keeps all records. Files for customers are made as `docs/RELEASING.md` says.
