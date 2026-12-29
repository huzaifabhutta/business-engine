# How tablets are connected securely inside a shop

Decided: 2026-12-29, in plan 020. Belongs to SEC-7. Built in plan 028.

## The problem

Tablets open the pages of the main computer over the shop's Wi-Fi. With plain HTTP, whoever is in the same Wi-Fi and knows how could read PINs and orders, or change a page on its way. A browser encrypts only if it trusts the certificate of the main computer, and it does not trust one that this computer made for itself.

It must also work without internet for days (section 2 of the requirements), and nobody in a restaurant should have to understand certificates.

## The ways

| Way | For it | Against it |
|---|---|---|
| **1. The shop has its own certificate authority.** The main computer makes it, and each tablet installs it once | Works without internet. No yearly cost. Chrome accepts authorities that were added on the device | One more step for each tablet. iPads need a second switch. Android shows a notice that the network may be monitored |
| **2. Public certificates** for a name of ours that leads to the shop's own address | Nothing to install on tablets | Finding the name needs internet, so tablets stop when it is down. Certificates of Let's Encrypt last 64 days from February 2027 and 45 days from February 2028, so a shop that is offline for long loses them. The names are public |
| **3. Our own tablet app** that knows the main computer's key | The safest, and the easiest for staff | A second program to build, publish and keep up to date |
| **4. Only the Wi-Fi password** | Nothing to do | Everyone who knows the password can listen |

## The decision

**Way 1**, as a step of connecting a tablet. Way 2 is ruled out, because selling must never depend on the internet. Way 3 can replace way 1 later without a change to the engine, because it uses the same encrypted connection.

How it is built (`App.Site/Sharing`):

- The main computer makes the authority at the first use. Its key is kept like all secrets of the computer (`SecretFiles`), and it never leaves the computer.
- The authority is limited to private addresses, and to names that end in `.local`. If its key is stolen, nobody can use it to imitate a bank. This limit is checked by the tablet. macOS, OpenSSL and GnuTLS were tried here, and they do.
- The page for connecting a tablet offers the certificate and shows its fingerprint. The same fingerprint is on the main computer, so that both can be compared.
- The certificate of the main computer is valid for 45 days in all and is renewed by itself, also when its address changes. Tablets do not notice. Browsers allow public certificates 200 days since March 2026, and 47 from March 2029. They say that other authorities are exempt, but at least one report shows a refusal.
- Plain HTTP is only answered for the main computer itself and for the page that offers the certificate. This is so from the first tablet on, also if the program is started with an address for everyone.

## What remains

- **The first step of each tablet** is not encrypted, because it cannot be. Someone who is in the Wi-Fi at that moment, and can change what passes through it, could give the tablet another certificate and show the right fingerprint beside it. The comparison finds mistakes, such as the wrong shop, but not such a person for sure. So a new tablet is best set up while no strangers are in that Wi-Fi.
- **A new address** of the main computer is a new page for a browser. The certificate still fits, but the tablet has to open the new address and be approved again. A fixed address in the router avoids that.
- **Another main computer** makes its own authority, so each tablet does the step once more.

## Still true

- The program listens only to its own computer. A manager has to switch on sharing over Wi-Fi. Only addresses of the building are opened, never one that the internet can reach.
- A shop that uses tablets needs a Wi-Fi for staff only, with WPA2 or WPA3 and a password that guests do not get. Guests need another one.
- It is to be tried on real tablets before a shop that pays us uses them (plan 025), because the steps on the page rest on documents and not on a test.

## Sources

- [Chrome and authorities that were added on the device](https://chromium.googlesource.com/chromium/src/+/main/net/data/ssl/chrome_root_store/faq.md)
- [Let's Encrypt: from 90 to 45 days](https://letsencrypt.org/2025/12/02/from-90-to-45)
- [Chromium and the validity of certificates](https://blog.nviso.eu/2026/07/22/intercepting-android-webview-traffic-under-new-certificate-validity-requirement-by-chromium/)
- [Apple: trusting certificates that a person installed](https://support.apple.com/102390)
- [Google: certificates on Android](https://support.google.com/pixelphone/answer/2844832)
