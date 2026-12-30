// What guests want who order on their own phone: orders that somebody has to look at, and calls. A line on every page, until all are answered.

import * as api from "./api.js";
import { count, lineTotal, rupees } from "./amounts.js";
import { action, h, openSheet, say, show } from "./dom.js";
import { dateAndTime } from "./parts.js";
import { explain, isKnown, t } from "./words.js";

const problem = error => say(explain(error), "bad");

// In case a change was missed.
const AskEvery = 20_000;

export function guestState(placeOf) {
  const line = h("button", { type: "button", class: "guest-line", hidden: true, onclick: openList });
  const list = h("div", { class: "guest-list" });

  // What somebody types stays while other things arrive.
  const reasons = new Map();
  let [requests, calls, shown] = [[], [], ""];
  let [asked, used] = [0, 0];
  let close = () => {};
  const open = () => requests.filter(r => r.isAccepted === null).length;
  const update = async () => {
    const turn = ++asked;
    const answers = await Promise.all([api.ask("ListRequests"), api.ask("ListCalls")]);
    if (turn < used) return;
    used = turn;
    [requests, calls] = answers;
    const now = JSON.stringify(answers);
    if (now === shown) return;
    shown = now;
    draw();
  };
  update().catch(() => {});
  const timer = setInterval(() => update().catch(() => {}), AskEvery);
  return { line, update: type => type === null || /^(request|call)\./.test(type) ? update() : null, stop: () => clearInterval(timer) };

  function openList() {
    close = openSheet(t("guests.title"), () => list);
    drawList();
  }

  function draw() {
    line.hidden = open() + calls.length === 0;
    show(line, open() > 0 && h("span", {}, t("guests.orders", { count: open() })), calls.length > 0 && h("span", {}, t("guests.calls", { count: calls.length })), h("span", { class: "guest-answer" }, t("guests.look")));
    drawList();
  }

  function drawList() {
    const typing = list.contains(document.activeElement) && document.activeElement.matches("input") ? document.activeElement : null;
    show(list,
      requests.length + calls.length === 0 && h("p", { class: "empty" }, t("guests.none")),
      calls.map(call => h("section", { class: "guest-card call" },
        h("h3", {}, h("bdi", {}, call.place)), h("p", {}, isKnown(`call.${call.topic}`) ? t(`call.${call.topic}`) : call.topic, " · ", h("bdi", {}, clock(call.calledAt))),
        h("div", { class: "actions" }, h("button", { type: "button", class: "main", onclick: action(() => answer("EndCall", { callId: call.callId }), problem) }, t("guests.going"))))),
      requests.map(request));
    typing?.focus();
  }

  function request({ content, requestedAt, isAccepted }) {
    const { orderId, lines } = content;
    const reason = reasons.get(orderId);
    const send = isYes => action(() => answer("AnswerRequest", { orderId, isAccepted: isYes, reason: isYes ? null : reason.value.trim() }), problem);
    return h("section", { class: "guest-card" },
      h("h3", {}, h("bdi", {}, placeOf(content) ?? t("guests.elsewhere"))), h("p", { class: "hint" }, h("bdi", {}, clock(requestedAt))),
      h("ul", { class: "plain" }, lines.map(l => h("li", {}, h("span", { class: "line-count" }, count(l.quantity)), h("span", { class: "line-name" }, h("bdi", {}, l.name),
        l.attributes?.note && h("small", {}, h("bdi", {}, l.attributes.note))), h("span", {}, rupees(lineTotal(l)))))),
      isAccepted !== null ? h("p", { class: "hint" }, t("guests.confirming"))
        : reason ? h("form", { onsubmit: send(false) }, h("label", { class: "field" }, h("span", {}, t("guests.why")), reason),
          h("div", { class: "actions" }, h("button", { type: "submit", class: "danger" }, t("guests.refuse")), h("button", { type: "button", onclick: () => { reasons.delete(orderId); drawList(); } }, t("cancel"))))
        : h("div", { class: "actions" },
          h("button", { type: "button", class: "main", onclick: send(true) }, t("guests.accept")),
          h("button", { type: "button", onclick: () => { reasons.set(orderId, h("input", { required: true, maxlength: 200, autocomplete: "off", placeholder: t("guests.why-example") })); drawList(); reasons.get(orderId).focus(); } }, t("guests.refuse"))));
  }

  async function answer(name, command) {
    try {
      await api.send(name, command);
    } finally {
      // Somebody else may have been quicker.
      await update();
    }

    // Whoever answered the last one goes on with their work. If somebody else did, the sheet stays and says so.
    if (open() + calls.length === 0) close();
  }
}

const clock = time => dateAndTime(time).split(" ")[1];
