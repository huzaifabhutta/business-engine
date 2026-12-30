// The frame around the pages of an owner, who can be anywhere. The same pages as at the site, but without a counter.

import * as api from "../../shared/api.js";
import { billsPage } from "../../shared/bills.js";
import { h, openedLater, say, show, turnTo } from "../../shared/dom.js";
import { findingsPage } from "../../shared/findings.js";
import { createFrame } from "../../shared/frame.js";
import { languageButton } from "../../shared/language.js";
import { readNames } from "../../shared/names.js";
import { receiptPage } from "../../shared/receipt.js";
import { reportsPage } from "../../shared/reports.js";
import { restaurant } from "../../businesses/restaurant/restaurant.js";
import { currentLanguage, explain, speak, t } from "../../shared/words.js";
import { accessPage } from "./access.js";
import { enter } from "./door.js";
import { moneyPage } from "./money.js";
import { nightPage } from "./night.js";
import "./words.js";

const app = document.getElementById("app");
let stop = () => {};
let current = null;

speak(api.recall("language") ?? "en");
api.onSignedOut(begin);
begin();

function begin() {
  stop();
  window.onhashchange = null;
  current?.close?.();
  current = null;
  if (!api.person()?.code || location.hash.startsWith("#/join/")) return enter(app, begin);
  work().catch(problem => {
    // Whoever was signed out is at the door already.
    if (!api.person()) return;
    const again = setTimeout(begin, 5000);
    stop = () => clearTimeout(again);
    show(app, h("main", { class: "start" }, h("div", { class: "start-card" }, h("h1", {}, explain(problem)), h("button", { type: "button", class: "quiet", onclick: leave }, t("sign-out")))));
  });
}

// React is only loaded for the page that needs it, because an owner often looks at the day over mobile data.
const employeesLater = site => openedLater({ name: "staff", title: "staff" },
  () => import("../../react/settings.js").then(pages => pages.employeesPage(site, { isOnSite: false, whenChanged: begin }), () => { throw new api.NoConnection(); }),
  problem => say(explain(problem), "bad"));

const leave = () => api.signOut().catch(() => {}).then(begin);

async function work() {
  const sites = (await api.ask("ListSites")).filter(s => s.isOwner);
  const site = await api.readSite(currentLanguage());
  speak(currentLanguage(), site.labels);
  document.title = site.businessName;
  const isVisitor = api.person().isVisitor;
  const business = site.modules.includes("restaurant") ? restaurant(site) : { setup: [], refresh: async () => {}, hiddenReports: [] };
  const goTo = (siteId, hash) => { api.moveTo(siteId); location.hash = hash; begin(); };
  const pages = [
    nightPage(sites, goTo, business.insteadOf), findingsPage(business.insteadOf), moneyPage(sites), reportsPage(business.hiddenReports), billsPage(site, { hasReceipts: !isVisitor, findDay: async () => (await api.ask("ReadNight", { date: null })).date }), ...business.setup, employeesLater(site),
    ...(isVisitor ? [] : [accessPage(site)]),
    receiptPage("bills", { take: documentId => api.send("CopyReceipt", { documentId }), readTax: null }),
  ];

  let page = h("main", { class: "page" });
  let opened = null;
  const choice = h("select", { "aria-label": t("owner.which"), onchange: () => goTo(choice.value, location.hash) },
    sites.map(s => h("option", { value: s.siteId, selected: s.siteId === api.device().siteId }, s.name)));
  await Promise.all([readNames(), business.refresh(null)]);
  const frame = createFrame({
    place: sites.length > 1 ? choice : h("strong", { class: "business" }, site.businessName), tools: languageButton(begin), leave,
    person: site.staff.find(user => user.userId === api.person().userId)?.name,
    alerts: isVisitor && h("p", { class: "visitor" }, t("owner.visitor")), page,
  });
  show(app, frame.element);

  // The cloud does not call. Whoever looks at the page again wants to see what is new.
  const read = async () => {
    try {
      await business.refresh(null);
      await current?.update?.(null);
    } catch { /* The next look reads everything again. */ }
  };
  const look = () => { if (document.visibilityState === "visible") read(); };
  api.onChanged(read);
  const timer = setInterval(look, 60000);
  document.addEventListener("visibilitychange", look);
  stop = () => { api.onChanged(() => {}); clearInterval(timer); document.removeEventListener("visibilitychange", look); };
  window.onhashchange = open;
  open();

  function open() {
    const [name, ...rest] = location.hash.slice(2).split("/");
    if (name === "join") return begin();
    if (location.hash === opened) return;
    opened = location.hash;
    const found = pages.find(p => p.name === name) ?? pages[0];
    const args = rest.map(decodeURIComponent);
    frame.showPages(pages, found.tabOf?.(args) ?? found.name);
    current?.close?.();
    page = turnTo(page, found.name);
    current = found.open(page, args) ?? null;
  }
}
