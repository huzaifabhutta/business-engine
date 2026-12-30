// The pages of the staff: which there are for whom, and which one is open.

import * as api from "../../shared/api.js";
import { billsPage } from "../../shared/bills.js";
import { cashPage } from "../../shared/cash.js";
import { copyState } from "../../shared/copy.js";
import { h, openedLater, say, show, turnTo, untilReleased } from "../../shared/dom.js";
import { createFrame } from "../../shared/frame.js";
import { guestState } from "../../shared/guests.js";
import { healthState } from "../../shared/health.js";
import { languageButton } from "../../shared/language.js";
import { readNames } from "../../shared/names.js";
import { ownPrinter, printerState } from "../../shared/printers.js";
import { receiptPage } from "../../shared/receipt.js";
import { restaurant } from "../../businesses/restaurant/restaurant.js";
import { behindSettings } from "../../shared/setup.js";
import { start } from "../../shared/start.js";
import { taxPage, taxState } from "../../shared/tax.js";
import { currentLanguage, explain, speak, t } from "../../shared/words.js";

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
  current?.release?.();
  current = null;

  // Someone can sign out or change the language while the pages still load. What was begun before must not go on then.
  const mine = ++turn;
  start(app, site => work(site, () => mine === turn).catch(problem => say(explain(problem), "bad")));
}

// Most people never open these pages, so their files are only loaded for whoever does.
const later = (name, roles, load) => openedLater({ name, title: name, roles }, () => load().catch(() => { throw new api.NoConnection(); }), problem => say(explain(problem), "bad"));
const settings = (name, roles, open) => later(name, roles, () => import("../../react/settings.js").then(open));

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
    ...business.pages, ...money, ...(site.isStation ? [cashPage(site)] : []),
    later("reports", ["Manager", "Owner"], () => import("../../shared/reports.js").then(file => file.reportsPage(business.hiddenReports))),
    later("findings", ["Manager", "Owner"], () => import("../../shared/findings.js").then(file => file.findingsPage(business.insteadOf))),
    receiptPage(business.home, { ownPrinter }), taxPage(),
    ...business.setup, ...behindSettings([
      settings("profile", ["Owner"], file => file.profilePage(begin)),
      settings("staff", ["Owner"], file => file.employeesPage(site, { isOnSite: true, whenChanged: readSite })),
      settings("settings", ["Manager", "Owner"], file => file.devicesPage(business.printing)),
    ].filter(mayOpen)),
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
