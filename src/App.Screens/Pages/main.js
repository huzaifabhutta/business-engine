// The frame around every page: who is signed in, where to go, and whether there is a connection.

import * as api from "./api.js";
import { billsPage } from "./bills.js";
import { cashPage } from "./cash.js";
import { copyState } from "./copy.js";
import { h, say, show, turnTo, untilReleased } from "./dom.js";
import { guestState } from "./guests.js";
import { healthState } from "./health.js";
import { ownPrinter, printerState } from "./printers.js";
import { receiptPage } from "./receipt.js";
import { reportsPage } from "./reports.js";
import { restaurant } from "./restaurant/restaurant.js";
import { devicesPage } from "./settings.js";
import { languageButton, start } from "./start.js";
import { taxPage, taxState } from "./tax.js";
import { explain, speak, t } from "./words.js";

const app = document.getElementById("app");
let stopListening = () => {};
let current = null;

speak(api.recall("language") ?? "en");
api.onSignedOut(begin);
begin();

function begin() {
  stopListening();
  window.onhashchange = null;
  current = null;
  start(app, work).catch(problem => say(explain(problem), "bad"));
}

async function work(site) {
  await untilReleased();
  const status = h("p", { class: "offline", hidden: true }, t("offline"));
  let page = h("main", { class: "page" });
  let opened = null;
  const tabs = h("nav", {});
  const copy = copyState();
  const tax = taxState();
  const health = healthState();
  const printers = printerState();
  const role = api.person().role;
  const business = site.modules.includes("restaurant") ? restaurant(site) : { pages: [], setup: [], home: "settings", refresh: async () => {}, printing: () => [], placeOf: () => null };
  const guests = guestState(business.placeOf);
  const money = site.isStation || role !== "Operator" ? [billsPage(site)] : [];
  const pages = [
    ...business.pages, ...money, ...(site.isStation ? [cashPage(site)] : []), reportsPage(site, business.hiddenReports), receiptPage(business.home, { ownPrinter }), taxPage(),
    ...business.setup, devicesPage(site, business.printing),
  ].filter(p => !p.roles || p.roles.includes(role));

  show(app,
    h("header", { class: pages.filter(p => p.title).length > 6 ? "many" : null },
      h("strong", { class: "business" }, site.businessName), tabs,
      h("div", { class: "who" }, tax.button, copy.button, h("span", {}, api.person().name), languageButton(begin),
        h("button", { type: "button", class: "quiet", onclick: () => api.signOut().catch(() => {}).then(begin) }, t("sign-out")))),
    status, health.line, printers.line, guests.line, page);

  await business.refresh(null).catch(problem => say(explain(problem), "bad"));
  window.onhashchange = open;
  open();
  const stopChanges = api.listen(async changed => {
    // New settings from the internet can be about anything.
    const type = changed === "settings.received" ? null : changed;
    try {
      await business.refresh(type);
      await current?.update?.(type);
      if (type === null || type === "tax.result") await tax.update();
      await guests.update(type);
    } catch { /* The next change, or the next connection, reads everything again. */ }
  }, isConnected => { status.hidden = isConnected; });
  stopListening = () => { stopChanges(); copy.stop(); tax.stop(); health.stop(); printers.stop(); guests.stop(); };

  function open() {
    // The browser can report an address that is open already. Opening it again would close it first, and an order that is still empty would be gone.
    if (location.hash === opened) return;
    opened = location.hash;
    const [name, ...rest] = location.hash.slice(2).split("/");
    const found = pages.find(p => p.name === name) ?? pages[0];
    if (!found) return;
    const args = rest.map(decodeURIComponent);
    const tab = found.tabOf?.(args) ?? found.name;
    show(tabs, pages.filter(p => p.title).map(p =>
      h("a", { href: `#/${p.name}`, "aria-current": p.name === tab ? "page" : null }, t(p.title))));
    current?.close?.();
    page = turnTo(page, found.name);
    current = found.open(page, args) ?? null;
  }
}
