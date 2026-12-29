# 020 Windows app and printing

Status: done
Depends on: 018, 019
Requirements: PLT-4, PLT-7, RCP-8, RCP-11, RCP-12, SEC-8
Needs from owner: none

## Problem

A cashier needs a fast, native Windows program that works with a keyboard, touch screen, receipt printer and cash drawer.

## What to build

- WPF app containing the site node: sign-in, orders, payment, closing and reports
- Printing for 58 mm, 80 mm and A4, with QR code, logo and Urdu
- Links from job destinations to printers, and cash drawer opening
- A written decision on secure tablet connections

**Not in this plan:** running on real Windows (plan 022).

## Acceptance criteria

- [x] AC-1: The app builds for x64 and ARM64 with 0 warnings, and includes .NET
- [x] AC-2: Screen logic is separate from the windows, and its tests pass on this Mac
- [x] AC-3: Receipt images for all three sizes, in English and Urdu, are checked by eye
- [x] AC-4: A simulated printer that is off, out of paper or fails halfway never affects a sale
- [x] AC-5: Tax keys are encrypted using Windows protection. This is confirmed on Windows in plan 022

## Design

- **`App.Printing`** (new library, no Windows features, knows only `Engine.Contracts`): draws receipts and jobs as black and white images. Pictures instead of printer text, because cheap printers have no Urdu letters.
- **Layout**: `PaperSize` (58 mm, 80 mm, A4) → `ReceiptPicture` → pages of dots. Words come from the receipt, so they stay as they were on the day of the sale. Fonts are shipped inside the library, so every computer prints the same.
- **Packages**: SkiaSharp and HarfBuzz (joined letters), QRCoder, all MIT. .NET has none of these outside Windows. ZXing.Net reads the QR codes in tests only.
- **Printer language**: `ReceiptPrinterCode` turns an image into ESC/POS: raster image, cut, drawer pulse. It is sent over the network (port 9100) or to a Windows printer. `IPrinter` is the outside boundary.
- **USB printers** have no address. Windows keeps a queue for each one, so `SpooledPrinter` puts the same bytes there and watches the queue until they are gone. `ISpooler` is the outside boundary: only `App.Windows` has one. Such a printer is saved as `local:` and its name.
- **Printing** (`App.Site/Printing`): runs beside the engine and starts after the sale is saved. Jobs wait in the engine's queue. They become *MayHavePrinted* before the first byte is sent, and *Printed* after the printer says so.
- **A receipt that never reached a printer** can be sent again as the same copy until the program stops. After the first byte, every further one is a new copy, marked Duplicate.
- **Printer links** belong to the computer, not to the business: a file in the data folder, changed by a manager. Another printer never changes `Engine.*`.
- **The engine gets two commands**, once: `OpenDrawer`, which puts an opening without a sale among the exceptions, and `RecordJobState`, with which the program notes how far a job came.
- **Printer settings** are commands of the site program (`SavePrinters`, `PrintTestPage`, `ReadPrinters`). The engine only checks who may send them.
- **A job that breaks off three times** is given up until somebody changes the printers or starts the program again, so nothing prints all night.
- **Tax keys**: `ISecretProtection` with Windows protection on Windows. Elsewhere, a key file that only the user can read. All secrets go through `SecretFiles`: today the cloud key and the code of a replacement. Punjab's service needs no key, only the registration number.
- **The recovery key stays readable**, because the owner has to copy it to paper. It opens backups only, and the records beside it are readable too.
- **Tablet connections**: `docs/decisions/tablet-connections.md`.
- **Screen logic** (`App.Desk`, no Windows features): one class for each screen, tested here. A screen is made of the same few parts: text fields, lists, actions and facts. All keys are handled there too, so the windows only draw it.
- **The app talks to the site through the API**, like a tablet, also when the site runs inside it. So there is one way for everything, and a service or another computer makes no difference.
- **Words** come from the word files of the browser pages.
- **Windows** (`App.Windows`): only layout and binding. WPF, because it builds completely on this Mac. WinUI 3 does not: its build tools are Windows programs. Another technology later would only replace `App.Windows/Views` and `MainWindow`. The window is written in C# instead of XAML, so that the compiler checks it here.
- **Start** (`App.Desk/Start`, tested here): `OwnSite` connects to a site that already runs on this computer, waits for the Windows service if there is one, and otherwise runs the site inside the app. `--connect` opens the app for another computer, and `--service` runs the site without a window.
- **Data folder**: on Windows, closed to everyone except the person who runs the program, the system and administrators.
- **Build**: `tools/build_windows_app.sh` makes both kinds with .NET inside, and checks each file that belongs to one kind of computer.
- **Not built:** other printer languages, printing from tablets directly, a designer for layouts.

## Tasks

### T1 Receipts as images
- [x] T1.1: 58 mm, 80 mm and A4 show every line, amount and word of the receipt, in English and Urdu
- [x] T1.2: Long names wrap and no text leaves the paper or covers other text
- [x] T1.3: Duplicate, test mode, return and tax status can be seen on every size

### T2 QR code and logo
- [x] T2.1: The QR code in the image can be read again and says exactly what the tax authority sent
- [x] T2.2: A logo is made smaller to fit. A file that is no picture is refused, and the receipt prints without it

### T3 Jobs and printer language
- [x] T3.1: A job shows its place, title, lines and notes in large letters, and the mark Reprint if it may already have printed
- [x] T3.2: The bytes for a printer give back exactly the same image, in parts that a small printer can hold

### T4 Printers that fail
- [x] T4.1: Off, out of paper, or cut off halfway: each has its own outcome, and nobody waits longer than the time limit
- [x] T4.2: It is known whether anything can have been printed

### T5 Printing at the site
- [x] T5.1: Each job is printed once at the printer of its destination, waits while that is off, and is marked Reprint if it may have printed
- [x] T5.2: A receipt comes out at the printer of its station, and a failure changes nothing about the sale
- [x] T5.3: The drawer opens for cash, and every opening without a sale is recorded

### T6 Printer settings
- [x] T6.1: A manager links destinations and stations to printers, chooses the paper, and prints a test page
- [x] T6.2: Staff see which printer needs help

### T7 Secrets and safe connections
- [x] T7.1: Tax keys and the cloud key are never on the disk as plain text on Windows
- [x] T7.2: The decision about secure tablet connections is written down with its reasons

### T8 Connection and sign-in without a window
- [x] T8.1: A new computer asks for approval, and people sign in with their PIN. Every other answer of the site has its own screen
- [x] T8.2: All words exist in English and Urdu, and are the same ones as in the browser

### T9 Orders
- [x] T9.1: Tables, takeaway and phone orders are taken, changed, moved, joined and cancelled, as in the browser
- [x] T9.2: What is not saved survives a restart, and two people can change one order

### T10 Payment
- [x] T10.1: Cash, digital, shared and by dish: the right amount is taken once, also when an answer is lost
- [x] T10.2: The receipt comes out at the printer of the counter, and can be seen and printed again

### T11 Closing and reports
- [x] T11.1: Cash is counted before the expected amount is known, and every report can be read
- [x] T11.2: A whole evening works with the keyboard alone

### T12 Printers without a network address
- [x] T12.1: A printer that is connected by USB prints like one in the network. Off, out of paper and stopped halfway each have their own outcome
- [x] T12.2: A manager chooses it from a list, and never has to type its name

### T13 Windows
- [x] T13.1: The app starts the site node inside itself, or connects to the one that runs as a Windows service
- [x] T13.2: It builds for x64 and ARM64 with 0 warnings and includes .NET

## Result

A cashier can work a whole evening in a native Windows program: tables, takeaway and phone orders, payment, receipts, closing and reports, with the keyboard alone or by touch, in English and Urdu. The program runs the site inside itself, beside a Windows service, or for a main computer elsewhere. Receipts and kitchen tickets are drawn as pictures and go to printers in the network or on USB. **The window has been built, but nobody has seen it run yet**, because it needs Windows (plan 022).

| Criterion | Test |
|---|---|
| AC-1 | `tools/build_windows_app.sh`, part of `check.sh --full`: both kinds with 0 warnings, with .NET, WPF, the database and the drawing library for the right kind of computer (about 335 MB each) |
| AC-2 | `Only_the_windows_app_uses_features_of_windows`, `A_table_is_served_with_the_keyboard_alone`, `A_full_evening_with_the_keyboard_alone_ends_with_reports_that_all_agree` |
| AC-3 | By eye for 58 mm, 80 mm and A4 in both languages, and `Every_line_amount_and_word_is_on_the_paper`, `Nothing_leaves_the_paper_or_covers_something_else` |
| AC-4 | `Whatever_happens_to_a_printer_the_sale_stays_the_same`, `The_counter_goes_on_selling_while_a_printer_is_busy` |
| AC-5 | `Every_secret_is_encrypted_from_the_beginning_and_comes_back`, `A_program_on_windows_without_protection_keeps_and_uses_no_secret`. `WindowsProtection` itself was only compiled |

Checked by hand: PLT-7, by building both kinds and reading for which computer each file was made.

**Changed on the way**

- Task T12 was added: many cheap receipt printers have only USB and no address.
- WPF instead of WinUI 3, whose build tools only run on Windows. Only `App.Windows/Views` and `MainWindow` depend on that.
- Long reports in the browser ended after 200 rows, with a total that was too low. This is repaired.
- The wait for a tax number left too little of the 5 seconds to draw the receipt on a slow computer. It now ends after 4.
- Two faults of the browser pages came to light because a test failed about once in twelve runs under load. A page that someone had left could draw itself over the next one when its answer came late. And a table that was tapped while the language changed could fall back to the table plan.
- Support reads on the screen which program to start for a repair. At first, the name was missing.
- The data folder is closed to other people of a Windows computer, but only if it was empty at the start. A shared folder stays open.

**Not proven, and for the owner to decide**

- Never tried on Windows: the look of the window, keys and touch, Windows protection, the service, USB printers and real paper. Expect mistakes there. Some newer printer drivers may want another kind of data.
- Menu, table plan, settings, bills, returns and taxes open in the browser (F9).
- Tablet connections are not encrypted yet. The way is decided, and it is now a plan of its own (028). It has to be ready before a paying shop uses tablets, so SEC-7 moved there. PLT-6 is proven in plan 022, on a computer without .NET.
- Windows protection belongs to the computer, so a harmful program on it could read the secrets.
- A cheap printer that never answers can lose a job unnoticed. Without paper, some do not open the drawer.
- There is no first set-up screen for a real business.
- The Urdu words and letters need a native reader.
