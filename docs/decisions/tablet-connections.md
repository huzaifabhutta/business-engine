# How tablets are connected securely inside a shop

Decided: 2026-12-29, in plan 020. Belongs to SEC-7. To be built in plan 028.

## The problem

Tablets open the pages of the main computer over the shop's Wi-Fi. Today this is plain HTTP. Whoever is in the same Wi-Fi and knows how can read PINs and orders, or change a page on its way. A browser encrypts only if it trusts the certificate of the main computer, and it does not trust one that this computer made for itself.

It must also work without internet for days (section 2 of the requirements), and nobody in a restaurant should have to understand certificates.

## The ways

| Way | For it | Against it |
|---|---|---|
| **1. The shop has its own certificate authority.** The main computer makes it, and each tablet installs it once | Works without internet. No yearly cost. Chrome accepts authorities that were added on the device | One more step for each tablet. iPads need a second switch. Android shows a notice that the network may be monitored |
| **2. Public certificates** for a name of ours that leads to the shop's own address | Nothing to install on tablets | Finding the name needs internet, so tablets stop when it is down. Certificates of Let's Encrypt last 64 days from February 2027 and 45 days from February 2028, so a shop that is offline for long loses them. The names are public |
| **3. Our own tablet app** that knows the main computer's key | The safest, and the easiest for staff | A second program to build, publish and keep up to date |
| **4. Only the Wi-Fi password** | Nothing to do. This is how it is today | Everyone who knows the password can listen |

## The decision

**Way 1**, as a step of connecting a tablet. Way 2 is ruled out, because selling must never depend on the internet. Way 3 can replace way 1 later without a change to the engine, because it uses the same encrypted connection.

How it is to be built:

- The main computer makes the authority at the first use. Its key is kept like all secrets of the computer (`SecretFiles`), and it never leaves the computer.
- The authority is limited to private addresses. If its key is stolen, nobody can use it to imitate a bank.
- The page for connecting a tablet offers the certificate and shows its fingerprint. The same fingerprint is on the main computer, so that both can be compared.
- The certificate of the main computer is renewed by itself, also when its address changes. Tablets do not notice.
- Once a shop has it, plain HTTP is only answered for the main computer itself and for the page that offers the certificate.

## Until then

- The program listens only to its own computer. A manager has to switch on sharing over Wi-Fi, and the screen says which Wi-Fi is suitable. Only addresses of the building are opened, never one that the internet can reach.
- A shop that uses tablets needs a Wi-Fi for staff only, with WPA2 or WPA3 and a password that guests do not get. Guests need another one.
- Way 1 must be ready before a shop that pays us uses tablets. It is to be tried on real tablets first, because this decision rests on documents and not on a test.

## Sources

- [Chrome and authorities that were added on the device](https://chromium.googlesource.com/chromium/src/+/main/net/data/ssl/chrome_root_store/faq.md)
- [Let's Encrypt: from 90 to 45 days](https://letsencrypt.org/2025/12/02/from-90-to-45)
