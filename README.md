# Business Engine

Software for running a business in Pakistan. A restaurant is the first kind of business. The engine below it knows nothing about restaurants, so pharmacies, marts and others can follow.

## Try it on this Mac

```
./demo.sh
```

This builds the program, makes an invented restaurant with eight weeks of sales, and opens it in the browser. The first start takes about a minute. Stop it with Ctrl+C.

1. Give the browser any name and press **Ask for approval**. The demonstration lets it in by itself.
2. Choose a person. The PIN of everyone is **2468**.

| Person | Role | Good for trying |
|---|---|---|
| Ayesha | Owner | Menu, reports, PINs |
| Hamza | Manager | Cancelling, returns, floor plan |
| Sana, Nadia | Cashier | Paying, cash, closing the day |
| Imran, Adeel, Kiran | Cashier | Taking orders |

Everything is invented, and every receipt says that it is a test. The data is in a folder of its own and is made again when you start it on another day.

To connect a tablet or phone in the same network, open **Settings** as Ayesha and press **Share over Wi-Fi**. Scan the picture with the tablet, or type the address below it into its browser. The tablet then leads you through trusting this computer, which is needed once. From then on, everything between them is encrypted.

## On Windows

**[docs/WINDOWS.md](docs/WINDOWS.md) leads you step by step through installing and testing it on a Windows computer.** The file to install is under the releases of this repository.

To make that file yourself, on a Mac or Linux:

```
tools/build_setup.sh test
```

This makes `artifacts/setup/BusinessEngine-Setup-VERSION-x64.exe`, the one file that a customer opens, and another for ARM computers. It installs the program, starts it with the computer, and lets it through the firewall in private networks. **F10** in the app opens the control panel. Removing the program keeps all records. `docs/RELEASING.md` explains keys, signatures and updates.

## For developers

- `docs/ENGINE.md`: what the engine does. `docs/TECHNICAL-REQUIREMENTS.md`: how well. `docs/CONVENTIONS.md`: how the code is written.
- `plans/`: how work is planned and checked. Newer plans are not part of the repository.
- Each kind of business has a program of its own, an edition: a folder in `src/Businesses`. `-p:Edition=Restaurant` builds it. Without that, everything is inside.
- Building needs the .NET 10 SDK and Node.js 24 or later. Node.js makes the pages for the browser and is not part of the program: whoever uses it installs neither.
- `./check.sh` runs every quick check, and `./check.sh --full` runs all of them. Both need Google Chrome for the tests of the screens.

## The copy in the cloud

`App.Cloud` receives the records of many sites into PostgreSQL. `App.Site --cloud https://ADDRESS` sends them. Sites change their own items, prices and staff, until `App.Cloud --manage BUSINESS-ID` moves them to the cloud. Then every site gets them from there. Both programs explain themselves when they are started with a word that they do not know, such as `--help`. Hosting follows in plan 024.
