// The page behind the code on a table. No account, no name and no app.

import { rupees } from "../../shared/amounts.js";
import { h, openSheet, show, turnTo } from "../../shared/dom.js";
import { ask, code } from "./api.js";
import { isSending, openCart, readCart, send } from "./cart.js";
import { menuPage } from "./menu.js";
import { openOrder, refreshOrder } from "./order.js";
import { say } from "./parts.js";
import { callButtons, tablePage } from "./table.js";
import { explain, isChosen, other, speak, spoken, t } from "./words.js";

const AskEvery = 4_000;
const MenuEvery = 5 * 60_000;

const app = document.getElementById("app");
let [menu, menuTime, state, view] = [null, 0, null, "menu"];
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
    await loadMenu();
    openCart();
    received(await ask("state"));
  } catch (problem) {
    return stopWith(explain(problem), h("button", { type: "button", class: "main", onclick: start }, t("again")));
  }

  frame();
  follow();
}

const stopWith = (text, ...more) => show(app, h("div", { class: "guest-alone" }, h("p", { role: "alert" }, text), more));

async function loadMenu() {
  menu = await ask("menu");
  menuTime = Date.now();
  if (!isChosen()) speak(menu.language === "ur" ? "ur" : "en");
  document.title = menu.business;
}

function frame() {
  page = h("main");
  bar = h("div", { class: "guest-bar" });
  tabs = h("nav", { class: "guest-tabs" });
  banner = h("p", { class: "offline", role: "alert", hidden: true });
  show(app,
    h("header", { class: "guest-head" },
      h("div", {}, h("h1", { dir: "auto" }, menu.business), h("span", { class: "badge", dir: "auto" }, menu.spot)),
      h("button", { type: "button", class: "quiet", lang: other(), onclick: () => { speak(other(), { isChoice: true }); frame(); } }, t("other-language"))),
    banner, page, h("footer", { class: "guest-foot" }, bar, tabs));
  drawPage();
  drawFoot();
}

function drawPage() {
  page = turnTo(page, view === "menu" ? "guest-menu" : "guest-table");
  drawCounts = view === "menu" ? menuPage(page, menu, drawFoot) : () => {};
  if (view !== "menu") tablePage(page, state, received);
}

function drawFoot() {
  const lines = readCart(menu);
  const [pieces, paisa] = [lines.reduce((sum, l) => sum + l.line.quantity, 0), lines.reduce((sum, l) => sum + l.paisa, 0)];
  show(bar, isSending() ? h("p", { class: "guest-sending", role: "status" }, t("sending"))
    : lines.length > 0 && h("button", { type: "button", class: "main wide", onclick: () => openOrder(() => menu, () => state.isOpen, drawFoot, submit) },
      h("span", { class: "guest-pieces" }, pieces), h("span", {}, t("review")), h("span", {}, rupees(paisa))));
  drawCounts();
  const waits = state.requests.some(r => r.state === "Requested");
  show(tabs,
    tab("menu", t("menu")), tab("table", t("table"), waits),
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
    // The menu of now shows what is different.
    say(explain(problem), "bad");
    await loadMenu().catch(() => {});
    if (view === "menu") drawPage();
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
    if (Date.now() - menuTime > MenuEvery) {
      const known = JSON.stringify(menu);
      await loadMenu();
      if (view === "menu" && JSON.stringify(menu) !== known) drawPage();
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
