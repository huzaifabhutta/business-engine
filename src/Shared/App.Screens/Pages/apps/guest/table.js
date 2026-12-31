// What became of the orders of this phone, the bill that it shares with everybody at the table, and how to reach the staff.

import { count, rupees, toPaisa, toThousandths } from "../../shared/amounts.js";
import { action, h, show } from "../../shared/dom.js";
import { ask } from "./api.js";
import { back, say, timeText } from "./parts.js";
import { explain, t } from "./words.js";

// A refusal is news for a while, and then only in the way.
const NewsTime = 30 * 60_000;

const paisaOf = line => Math.round(toPaisa(line.unitPrice) * toThousandths(line.quantity) / 1000);

const isOver = order => order.isPaid || order.status === "Cancelled";

const requestsOf = state => state.requests.filter(r => r.state === "Requested" || r.state === "Accepted"
  || ((r.state === "Refused" || r.state === "TimedOut") && Date.now() - new Date(r.answerBy) < NewsTime));

// How far everything is, in a few words, or nothing.
export function stateOf(state) {
  if (state.requests.some(r => r.state === "Requested")) return t("waiting");
  const order = state.orders.find(o => !isOver(o));
  return order ? t(`status.${order.status}`) : null;
}

export function statusPage(guest, { head, page, foot }) {
  let [shown, called] = [null, null];
  show(head, h("div", {}, h("h1", { dir: "auto" }, guest.offer.business), h("span", { class: "badge", dir: "auto" }, guest.offer.spot)), back(guest));
  return () => {
    const { state } = guest;
    const [now, calls] = [JSON.stringify([state.requests, state.orders]), JSON.stringify([state.calls, guest.canOrder])];
    if (now !== shown) drawOrders(guest, page);
    if (calls !== called) drawFoot(guest, foot);
    [shown, called] = [now, calls];
  };
}

function drawOrders(guest, page) {
  const { state } = guest;
  const requests = requestsOf(state);
  show(page,
    requests.length + state.orders.length === 0 && h("p", { class: "empty" }, t("no-orders")),
    requests.map(r => card(r, requestTitle(r), r.state === "Requested" ? "waiting" : r.state === "Accepted" ? "" : "bad",
      [r.state === "Requested" && t("waiting-explain"), r.state === "Refused" && r.reason && h("bdi", {}, r.reason), r.state === "TimedOut" && t("nobody")],
      r.state === "Requested" && h("button", { type: "button", onclick: action(async () => { guest.received(await ask("withdraw", { orderId: r.orderId })); say(t("taken-back")); }, problem => say(explain(problem), "bad")) }, t("take-back")))),
    state.orders.map(o => card(o, o.isPaid ? t("status.paid") : t(`status.${o.status}`), isOver(o) ? "over" : "", [!isOver(o) && t("whole-table")],
      h("p", { class: "guest-total" }, h("span", {}, t("total")), h("strong", {}, rupees(o.lines.reduce((sum, l) => sum + paisaOf(l), 0)))),
      !isOver(o) && h("p", { class: "hint" }, t("tax")))));
}

const requestTitle = request => request.state === "Requested" ? t("waiting") : request.state === "Accepted" ? t("status.Accepted") : t("refused");

// How far it is stands large on top, so that it is read from an arm's length.
const card = (order, title, kind, explanation, ...more) => {
  const words = explanation.filter(Boolean);
  return h("section", { class: `guest-card ${kind}` },
    h("div", { class: "guest-hero" }, h("h2", {}, title), words.length > 0 && h("p", {}, words)),
    h("ul", {}, order.lines.map(l => h("li", {},
      h("span", { class: "line-count" }, count(l.quantity)), h("span", { class: "line-name" }, h("bdi", {}, l.name), l.note && h("small", {}, h("bdi", {}, l.note))), h("span", {}, rupees(paisaOf(l)))))),
    more);
};

function drawFoot(guest, foot) {
  const { state } = guest;

  // The newest one counts, because somebody may have come and gone since the first.
  const calls = ["staff", "bill"].map(topic => ({ topic, call: state.calls.filter(c => c.topic === topic).at(-1) }));
  show(foot,
    calls.filter(({ call }) => call).map(({ topic, call }) => h("p", { class: call.isAnswered ? "guest-called good-text" : "guest-called", role: "status" },
      `${t(`call.${topic}`)}: `, call.isAnswered ? t("coming") : t("called", { time: timeText(call.calledAt) }))),
    guest.canOrder && h("button", { type: "button", class: "guest-go", onclick: guest.home }, t("add-more")),
    h("div", { class: "guest-calls" }, calls.map(({ topic, call }) => h("button", {
      type: "button", class: topic === "bill" ? "guest-go pay" : "guest-go second", disabled: call && !call.isAnswered,
      onclick: action(async () => guest.received(await ask("call", { topic })), problem => say(explain(problem), "bad")),
    }, t(`call.${topic}`)))));
}
