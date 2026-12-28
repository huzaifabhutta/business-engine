# Business Engine

Software for running a business in Pakistan. A restaurant is the first kind of business. The engine below it knows nothing about restaurants, so pharmacies, marts and others can follow.

## Try it on this Mac

```
./demo.sh
```

This builds the program, makes an invented restaurant with two weeks of sales, and opens it in the browser. The first start takes about a minute. Stop it with Ctrl+C.

1. Give the browser any name and press **Ask for approval**. The demonstration lets it in by itself.
2. Choose a person. The PIN of everyone is **2468**.

| Person | Role | Good for trying |
|---|---|---|
| Ayesha | Owner | Menu, reports, PINs |
| Hamza | Manager | Cancelling, returns, table plan |
| Sana | Cashier | Paying, cash, closing the day |
| Imran, Adeel, Kiran | Cashier | Taking orders |

Everything is invented, and every receipt says that it is a test. The data is in a folder of its own and is made again when you start it on another day.

To connect a tablet or phone in the same network, start it with `./demo.sh --address http://0.0.0.0:5080` and type the address that it prints into the browser of the tablet. **Settings** shows the same address. Do this only in a network that you trust, because the connection is not encrypted yet.

## For developers

- `docs/ENGINE.md`: what the engine does. `docs/TECHNICAL-REQUIREMENTS.md`: how well. `docs/CONVENTIONS.md`: how the code is written.
- `plans/`: what is built next, one plan after another.
- `./check.sh` runs every quick check, and `./check.sh --full` runs all of them. Both need Google Chrome for the tests of the screens.

## The copy in the cloud

`App.Cloud` receives the records of many sites into PostgreSQL. `App.Site --cloud https://ADDRESS` sends them. Sites change their own items, prices and staff, until `App.Cloud --manage BUSINESS-ID` moves them to the cloud. Then every site gets them from there. Both programs explain themselves when they are started with a word that they do not know, such as `--help`. Hosting follows in plan 024.
