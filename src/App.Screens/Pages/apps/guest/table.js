// What became of the orders of this phone, and the bill that it shares with everybody at the table.

import { count, rupees, toPaisa, toThousandths } from "../../shared/amounts.js";
import { action, h, show } from "../../shared/dom.js";
import { ask } from "./api.js";
import { say, timeText } from "./parts.js";
import { explain, t } from "./words.js";

// A refusal is news for a while, and then only in the way.
const NewsTime = 30 * 60_000;

const paisaOf = line => Math.round(toPaisa(line.unitPrice) * toThousandths(line.quantity) / 1000);

export function tablePage(page, state, received) {
  const requests = state.requests.filter(r => r.state === "Requested" || r.state === "Accepted"
    || ((r.state === "Refused" || r.state === "TimedOut") && Date.now() - new Date(r.answerBy) < NewsTime));
  show(page,
    requests.length + state.orders.length === 0 && h("p", { class: "empty" }, t("no-orders")),
    requests.map(r => card(r, requestTitle(r), r.state === "Requested" ? "waiting" : r.state === "Accepted" ? "" : "bad",
      r.state === "Requested" && [
        h("p", { class: "hint" }, t("waiting-explain")),
        h("button", { type: "button", onclick: action(async () => { received(await ask("withdraw", { orderId: r.orderId })); say(t("taken-back")); }, problem => say(explain(problem), "bad")) }, t("take-back")),
      ],
      r.state === "Refused" && r.reason && h("p", {}, h("bdi", {}, r.reason)),
      r.state === "TimedOut" && h("p", {}, t("nobody")))),
    state.orders.map(o => card(o, o.isPaid ? t("status.paid") : t(`status.${o.status}`), o.isPaid || o.status === "Cancelled" ? "over" : "",
      h("p", { class: "guest-total" }, h("span", {}, t("total")), h("strong", {}, rupees(o.lines.reduce((sum, l) => sum + paisaOf(l), 0)))),
      !o.isPaid && o.status !== "Cancelled" && h("p", { class: "hint" }, t("whole-table"), " ", t("tax")))));
}

const requestTitle = request => request.state === "Requested" ? t("waiting") : request.state === "Accepted" ? t("status.Accepted") : t("refused");

const card = (order, title, kind, ...more) => h("section", { class: `guest-card ${kind}` },
  h("h2", {}, title),
  h("ul", {}, order.lines.map(l => h("li", {},
    h("span", { class: "line-count" }, count(l.quantity)), h("span", { class: "line-name" }, h("bdi", {}, l.name), l.note && h("small", {}, h("bdi", {}, l.note))), h("span", {}, rupees(paisaOf(l)))))),
  more);

export function callButtons(state, received) {
  return ["staff", "bill"].map(topic => {
    // The newest one counts, because somebody may have come and gone since the first.
    const call = state.calls.filter(c => c.topic === topic).at(-1);
    return h("div", { class: "guest-call" },
      h("button", { type: "button", class: "wide", disabled: call && !call.isAnswered, onclick: action(async () => received(await ask("call", { topic })), problem => say(explain(problem), "bad")) }, t(`call.${topic}`)),
      call && h("p", { class: call.isAnswered ? "hint good-text" : "hint", role: "status" }, call.isAnswered ? t("coming") : t("called", { time: timeText(call.calledAt) })));
  });
}
