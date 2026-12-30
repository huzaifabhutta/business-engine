// The pages of the staff: which there are for whom, and which one is open.

import * as api from "./api.js";
import { billsPage } from "./bills.js";
import { cashPage } from "./cash.js";
import { copyState } from "./copy.js";
import { h, say, show, turnTo, untilReleased } from "./dom.js";
import { employeesPage } from "./employees.js";
import { findingsPage } from "./findings.js";
import { createFrame } from "./frame.js";
import { guestState } from "./guests.js";
import { healthState } from "./health.js";
import { readNames } from "./names.js";
import { ownPrinter, printerState } from "./printers.js";
import { profilePage } from "./profile.js";
import { receiptPage } from "./receipt.js";
import { reportsPage } from "./reports.js";
import { restaurant } from "./restaurant/restaurant.js";
import { devicesPage } from "./settings.js";
import { behindSettings } from "./setup.js";
import { languageButton, start } from "./start.js";
import { taxPage, taxState } from "./tax.js";
import { currentLanguage, explain, speak, t } from "./words.js";

const app = document.getElementById("app");
let stopListening = () => {};
let current = null;
let turn = 0;
let isAtTheDoor = false;

speak(api.recall("language") ?? "en");
api.onSignedOut(goToTheDoor);
begin();

// The answer to signing out and the open connection both say it. The second one must not interrupt whoever signs in by then.
function goToTheDoor() {
  if (!isAtTheDoor) begin();
}

function begin() {
  isAtTheDoor = !api.person();
  stopListening();
  stopListening = () => {};
  window.onhashchange = null;
  current = null;

  // Someone can sign out or change the language while the pages still load. What was begun before must not go on then.
  const mine = ++turn;
  start(app, site => work(site, () => mine === turn)).catch(problem => say(explain(problem), "bad"));
}

async function work(site, isWanted) {
  await untilReleased();
  if (!isWanted()) return;
  isAtTheDoor = false;
  const readSite = async () => { Object.assign(site, await api.readSite(currentLanguage())); };
  const status = h("p", { class: "offline", hidden: true }, t("offline"));
  let page = h("main", { class: "page" });
  let opened = null;
  const copy = copyState();
  const tax = taxState();
  const health = healthState();
  const printers = printerState();
  const role = api.person().role;
  const business = site.modules.includes("restaurant") ? restaurant(site) : { pages: [], setup: [], home: "settings", refresh: async () => {}, printing: () => [], placeOf: () => null };
  const guests = guestState(business.placeOf);
  const stopStates = () => { copy.stop(); tax.stop(); health.stop(); printers.stop(); guests.stop(); };
  stopListening = stopStates;
  const money = site.isStation || role !== "Operator" ? [billsPage(site)] : [];
  const mayOpen = page => !page.roles || page.roles.includes(role);
  const pages = [
    ...business.pages, ...money, ...(site.isStation ? [cashPage(site)] : []), reportsPage(business.hiddenReports), findingsPage(business.insteadOf), receiptPage(business.home, { ownPrinter }), taxPage(),
    ...business.setup, ...behindSettings([profilePage(begin), employeesPage(site, { isOnSite: true, whenChanged: readSite }), devicesPage(business.printing)].filter(mayOpen)),
  ].filter(mayOpen);

  const frame = createFrame({
    place: h("strong", { class: "business" }, site.businessName), person: api.person().name, tools: [tax.button, copy.button, languageButton(begin)],
    leave: () => api.signOut().catch(() => {}).then(goToTheDoor), alerts: [status, health.line, printers.line, guests.line], page,
  });
  show(app, frame.element);

  await Promise.all([readNames(), business.refresh(null)]).catch(problem => say(explain(problem), "bad"));
  if (!isWanted()) return;
  window.onhashchange = open;
  open();
  const stopChanges = api.listen(async changed => {
    // New settings from the internet can be about anything.
    const type = changed === "settings.received" ? null : changed;
    try {
      if (type === null || type === "settings.applied") await Promise.all([readNames(), readSite()]);
      await business.refresh(type);
      await current?.update?.(type);
      if (type === null || type === "tax.result") await tax.update();
      await guests.update(type);
    } catch { /* The next change, or the next connection, reads everything again. */ }
  }, isConnected => { status.hidden = isConnected; });
  stopListening = () => { stopChanges(); stopStates(); };

  function open() {
    // The browser can report an address that is open already. Opening it again would close it first, and an order that is still empty would be gone.
    if (location.hash === opened) return;
    opened = location.hash;
    const [name, ...rest] = location.hash.slice(2).split("/");
    const found = pages.find(p => p.name === name) ?? pages[0];
    if (!found) return;
    const args = rest.map(decodeURIComponent);
    frame.showPages(pages, found.tabOf?.(args) ?? found.name);
    current?.close?.();
    page = turnTo(page, found.name);
    current = found.open(page, args) ?? null;
  }
}
