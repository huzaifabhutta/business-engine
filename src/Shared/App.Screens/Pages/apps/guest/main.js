// The page behind the code on a table. No account, no name and no app.

import { h, show, turnTo } from "../../shared/dom.js";
import { ask, code, NoConnection } from "./api.js";
import { isSending, openCart, send } from "./cart.js";
import { catalogPage } from "./catalog.js";
import { itemPage } from "./item.js";
import { orderPage } from "./order.js";
import { messages, say } from "./parts.js";
import { statusPage } from "./table.js";
import { adaptWords, explain, isChosen, speak, spoken, t } from "./words.js";

const AskEvery = 4_000;
const CatalogEvery = 5 * 60_000;
const pages = { catalog: catalogPage, item: itemPage, order: orderPage, table: statusPage };

const app = document.getElementById("app");
let [offer, catalogTime, state, view] = [null, 0, null, { name: "catalog" }];
let [head, banner, page, foot] = [];
let refresh = () => {};
let isOffline = false;
let [timer, isAsking, listPlace] = [null, false, 0];

// What the pages need of each other.
const guest = {
  get offer() { return offer; },
  get state() { return state; },
  get canOrder() { return state.isOpen && !state.isPaused; },
  go, home, submit, received,
  draw: () => { drawPage(); },
  refresh: () => refresh(),
};

// Another table was scanned while this page was open.
window.addEventListener("hashchange", () => location.reload());

// The Back button of the phone leads to the page before, and not away from the table.
window.addEventListener("popstate", () => turn(history.state?.name ? history.state : { name: "catalog" }));
document.addEventListener("visibilitychange", () => { if (!document.hidden) wake(); });

async function start() {
  speak(spoken());
  if (!code()) return stopWith(t("scan"));
  show(app, h("p", { class: "guest-alone", role: "status" }, t("loading")));
  try {
    await loadCatalog();
    openCart();
    received(await ask("state"));
  } catch (problem) {
    return stopWith(explain(problem), h("button", { type: "button", class: "main", onclick: start }, t("again")));
  }

  head = h("header", { class: "guest-head" });
  banner = h("p", { class: "offline", role: "alert", hidden: true });
  page = h("main");
  foot = h("div", { class: "guest-foot" });
  show(app, head, banner, page, h("footer", {}, messages, foot));
  if (history.state?.name) view = history.state;
  drawPage();
  follow();
}

const stopWith = (text, ...more) => {
  page = undefined;
  show(app, h("div", { class: "guest-alone" }, h("p", { role: "alert" }, text), more));
};

async function loadCatalog() {
  const next = await ask("catalog");

  // A kind of business can have its own words.
  const kind = next.kind ? await import(`/screens/businesses/${next.kind}/guest.js`).catch(() => { throw new NoConnection(); }) : null;
  if (kind) adaptWords(kind.words);
  offer = { ...next, wishesFor: kind?.wishesFor ?? (() => []) };
  catalogTime = Date.now();
  if (!isChosen()) speak(offer.language === "ur" ? "ur" : "en");
  document.title = offer.business;
}

/** Opens a page. With `instead`, the one before is not found again with the Back button. */
function go(name, { itemId = null, instead = false } = {}) {
  const next = { name, itemId };
  if (instead && history.state?.name) history.replaceState(next, ""); else history.pushState(next, "");
  turn(next);
}

function home() {
  if (history.state?.name) history.back(); else turn({ name: "catalog" });
}

function turn(next) {
  if (view.name === "catalog" && page) listPlace = page.scrollTop;
  view = next;
  if (page) drawPage();
}

function drawPage() {
  // Whoever comes back to an item that is gone sees the list.
  if (view.name === "item" && !offer.catalog.entries.some(e => e.itemId === view.itemId)) view = { name: "catalog" };
  page = turnTo(page, `guest-${view.name}`);
  head.className = "guest-head";
  refresh = pages[view.name](guest, { head, page, foot }, view.itemId) ?? (() => {});
  if (view.name === "catalog") page.scrollTop = listPlace;
  drawState();
}

function drawState() {
  banner.hidden = guest.canOrder && !isOffline;
  banner.textContent = t(isOffline ? "no-connection" : state.isOpen ? "refused:selfordering.paused" : "closed");
  refresh();
}

// Everything that the cloud says goes through here.
function received(next) {
  const before = state;
  state = next;
  if (!page) return;
  isOffline = false;
  for (const { orderId } of before.requests.filter(r => r.state === "Requested")) {
    const now = next.requests.find(r => r.orderId === orderId);
    if (!now || now.state === "Accepted") say(t("accepted"));
    else if (now.state === "Refused") say([t("refused"), now.reason].filter(Boolean).join(": "), "bad");
    else if (now.state === "TimedOut") say(t("nobody"), "bad");
  }

  // On the page with the orders, it stands below the button.
  if (view.name !== "table" && before.calls.some(c => !c.isAnswered) && next.calls.length > 0 && next.calls.every(c => c.isAnswered)) say(t("coming"));
  drawState();
}

async function submit() {
  drawState();
  try {
    const next = await send();
    if (!next) { say(t("still-sending"), "bad"); return; }
    received(next);
    if (view.name !== "table") go("table", { instead: true });
    say(t(next.requests.some(r => r.state === "Requested") && !next.orders.some(o => !o.isPaid && o.status !== "Cancelled") ? "sent-first" : "sent"));
  } catch (problem) {
    // The offer of now shows what is different.
    say(explain(problem), "bad");
    await loadCatalog().catch(() => {});
    drawState();
  }
}

function wake() {
  if (!page || isAsking) return;
  clearTimeout(timer);
  follow();
}

async function follow() {
  isAsking = true;
  try {
    if (isSending()) await submit();
    if (Date.now() - catalogTime > CatalogEvery) {
      const known = JSON.stringify(offer);
      await loadCatalog();
      if (view.name === "catalog" && JSON.stringify(offer) !== known) { listPlace = page.scrollTop; drawPage(); }
    }

    received(await ask("state"));
  } catch (problem) {
    if (problem.code === "selfordering.code-unknown") return stopWith(explain(problem));
    if (!problem.code) { isOffline = true; drawState(); }
  } finally {
    isAsking = false;
  }

  if (!document.hidden) timer = setTimeout(follow, AskEvery);
}

start();
