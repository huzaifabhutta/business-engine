// The page behind the code on a table. No account, no name and no app.

import { rupees } from "../../shared/amounts.js";
import { h, openSheet, show, turnTo } from "../../shared/dom.js";
import { ask, code, NoConnection } from "./api.js";
import { isSending, openCart, readCart, send } from "./cart.js";
import { catalogPage } from "./catalog.js";
import { openOrder, refreshOrder } from "./order.js";
import { say } from "./parts.js";
import { callButtons, tablePage } from "./table.js";
import { adaptWords, explain, isChosen, other, speak, spoken, t } from "./words.js";

const AskEvery = 4_000;
const CatalogEvery = 5 * 60_000;

const app = document.getElementById("app");
let [offer, catalogTime, state, view] = [null, 0, null, "catalog"];
let [page, bar, tabs, banner, calls] = [];
let drawCounts = () => {};
let isOffline = false;
let [timer, isAsking] = [null, false];

// Another table was scanned while this page was open.
window.addEventListener("hashchange", () => location.reload());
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

  frame();
  follow();
}

const stopWith = (text, ...more) => show(app, h("div", { class: "guest-alone" }, h("p", { role: "alert" }, text), more));

async function loadCatalog() {
  offer = await ask("catalog");

  // A kind of business can have its own words.
  if (offer.kind) adaptWords((await import(`/screens/businesses/${offer.kind}/guest.js`).catch(() => { throw new NoConnection(); })).words);
  catalogTime = Date.now();
  if (!isChosen()) speak(offer.language === "ur" ? "ur" : "en");
  document.title = offer.business;
}

function frame() {
  page = h("main");
  bar = h("div", { class: "guest-bar" });
  tabs = h("nav", { class: "guest-tabs" });
  banner = h("p", { class: "offline", role: "alert", hidden: true });
  show(app,
    h("header", { class: "guest-head" },
      h("div", {}, h("h1", { dir: "auto" }, offer.business), h("span", { class: "badge", dir: "auto" }, offer.spot)),
      h("button", { type: "button", class: "quiet", lang: other(), onclick: () => { speak(other(), { isChoice: true }); frame(); } }, t("other-language"))),
    banner, page, h("footer", { class: "guest-foot" }, bar, tabs));
  drawPage();
  drawFoot();
}

function drawPage() {
  page = turnTo(page, view === "catalog" ? "guest-catalog" : "guest-table");
  drawCounts = view === "catalog" ? catalogPage(page, offer, drawFoot) : () => {};
  if (view !== "catalog") tablePage(page, state, received);
}

function drawFoot() {
  const lines = readCart(offer);
  const [pieces, paisa] = [lines.reduce((sum, l) => sum + l.line.quantity, 0), lines.reduce((sum, l) => sum + l.paisa, 0)];
  show(bar, isSending() ? h("p", { class: "guest-sending", role: "status" }, t("sending"))
    : lines.length > 0 && h("button", { type: "button", class: "main wide", onclick: () => openOrder(() => offer, () => state.isOpen, drawFoot, submit) },
      h("span", { class: "guest-pieces" }, pieces), h("span", {}, t("review")), h("span", {}, rupees(paisa))));
  drawCounts();
  const waits = state.requests.some(r => r.state === "Requested");
  show(tabs,
    tab("catalog", t("catalog")), tab("table", t("table"), waits),
    h("button", { type: "button", onclick: openCalls }, t("call"), state.calls.some(c => !c.isAnswered) && h("span", { class: "guest-dot" })));
  banner.hidden = state.isOpen && !isOffline;
  banner.textContent = t(isOffline ? "no-connection" : "closed");

  function tab(name, title, isBusy = false) {
    return h("button", { type: "button", "aria-current": view === name ? "page" : null, onclick: () => { view = name; drawPage(); drawFoot(); } }, title, isBusy && h("span", { class: "guest-dot" }));
  }
}

function openCalls() {
  openSheet(t("call"), () => {
    calls = h("div", { class: "guest-calls" });
    drawCalls();
    return calls;
  });
}

const drawCalls = () => calls && show(calls, callButtons(state, received));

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

  if (view === "table" && JSON.stringify(before) !== JSON.stringify(next)) tablePage(page, state, received);
  drawFoot();
  drawCalls();
  refreshOrder();
}

async function submit() {
  drawFoot();
  try {
    const next = await send();
    if (!next) { say(t("still-sending"), "bad"); return; }
    view = "table";
    received(next);
    drawPage();
    say(t(next.requests.some(r => r.state === "Requested") && !next.orders.some(o => !o.isPaid && o.status !== "Cancelled") ? "sent-first" : "sent"));
  } catch (problem) {
    // The offer of now shows what is different.
    say(explain(problem), "bad");
    await loadCatalog().catch(() => {});
    if (view === "catalog") drawPage();
    drawFoot();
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
      if (view === "catalog" && JSON.stringify(offer) !== known) drawPage();
    }

    received(await ask("state"));
  } catch (problem) {
    if (problem.code === "selfordering.code-unknown") return stopWith(explain(problem));
    if (!problem.code) { isOffline = true; drawFoot(); }
  } finally {
    isAsking = false;
  }

  if (!document.hidden) timer = setTimeout(follow, AskEvery);
}

start();
