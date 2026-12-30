// What a kitchen or bar has to stop, and then what it has to make, the oldest first.

import * as api from "../../shared/api.js";
import { count, toThousandths } from "../../shared/amounts.js";
import { action, h, say, show } from "../../shared/dom.js";
import { icon } from "../../shared/icons.js";
import { nameOf } from "../../shared/names.js";
import { isSilenced, isSoundOn, ring, turnSound, wake } from "../../shared/sound.js";
import { explain, t } from "../../shared/words.js";
import { LateMinutes } from "./cooking.js";
import { data, minutesSince, newestOnly } from "./data.js";
import { soldOutButton } from "./sold-out.js";

const problem = error => say(explain(error), "bad");

// After how many minutes an order looks different, and the word for it. The longest first.
const ages = [{ from: LateMinutes, name: "late" }, { from: 15, name: "waiting" }];
const screens = () => data.places.filter(p => p.isActive && p.hasScreen);

export const kitchenPage = {
  name: "kitchen",
  title: "kitchen",
  open(page) {
    let shown = { placeId: null, tickets: [] };

    // Whatever was there when this place was opened makes no sound.
    let heard = new Set();

    // Each screen hangs in one place, so it remembers which.
    const place = () => screens().find(p => p.placeId === api.recall("place")) ?? screens()[0];
    const read = newestOnly(async () => {
      const placeId = place()?.placeId ?? null;
      return { placeId, tickets: placeId ? await api.ask("restaurant.ListKitchenTickets", { placeId }) : [] };
    }, answer => {
      const isSamePlace = answer.placeId === shown.placeId;
      shown = answer;
      const numbers = answer.tickets.map(ticket => ticket.number);
      if (isSamePlace && answer.tickets.some(ticket => !ticket.doneAt && !heard.has(ticket.number))) ring();
      heard = new Set([...(isSamePlace ? heard : []), ...numbers]);
    });
    const refresh = () => read().then(render, problem);

    render();
    refresh();
    const clock = setInterval(render, 20000);
    const touched = () => { if (isSilenced()) wake().then(render); };
    window.addEventListener("click", touched);
    wake().then(render);
    return {
      update(type) {
        if (type === "item.availability") render();
        if (type === null || type.startsWith("order.") || type === "restaurant.save-place" || type === "restaurant.finish-kitchen-ticket") refresh();
      },
      close() {
        clearInterval(clock);
        window.removeEventListener("click", touched);
      },
    };

    function render() {
      const here = place();
      if (!here) return show(page, h("p", { class: "empty" }, t("no-places")));
      const tickets = shown.placeId === here.placeId ? shown.tickets : [];
      const done = tickets.filter(k => k.doneAt);

      // What must stop comes first. At the end of a long list, it would be seen when the dish is already made.
      const open = tickets.filter(k => !k.doneAt).sort((a, b) => (b.kind === "Cancelled") - (a.kind === "Cancelled"));
      show(page,
        h("div", { class: "kitchen-head" },
          screens().length > 1 && h("div", { class: "groups" }, screens().map(p =>
            h("button", { type: "button", "aria-pressed": p === here ? "true" : "false", onclick: () => { api.keep("place", p.placeId); render(); refresh(); } }, p.name))),
          h("button", { type: "button", class: "with-icon", "aria-pressed": isSoundOn() ? "true" : "false", onclick: () => turnSound(!isSoundOn()).then(render) },
            icon(isSoundOn() ? "sound" : "silent"), t(isSoundOn() ? "sound-on" : "sound-off"))),
        isSilenced() && h("p", { class: "sound-hint" }, t("sound-touch")),
        open.length > 1 && h("ul", { class: "to-make", "aria-label": t("to-make") }, toMake(tickets).map(([name, quantity]) => h("li", {}, h("b", {}, count(quantity / 1000)), name))),
        h("div", { class: "jobs" }, open.map(card)),
        open.length === 0 && shown.placeId === here.placeId && h("p", { class: "empty" }, t("kitchen-empty")),
        done.length > 0 && h("section", {}, h("h1", {}, t("finished")), h("div", { class: "rows" }, done.map(finished))),
        h("div", { class: "actions" }, soldOutButton()));
    }

    function finish(ticket, isDone) {
      return action(async () => {
        await api.send("restaurant.FinishKitchenTicket", { number: ticket.number, isDone });
        await refresh();
      }, problem);
    }

    function card(ticket) {
      const isCancelled = ticket.kind === "Cancelled";
      const minutes = minutesSince(ticket.sentAt);
      const age = isCancelled ? null : ages.find(a => minutes >= a.from)?.name;
      return h("article", { class: `job ${isCancelled ? "cancelled" : age ?? ""}`, "data-ticket": ticket.number },
        h("div", { class: "job-head" }, h("h2", {}, titleOf(ticket)), h("span", {}, age && h("strong", {}, t(age)), t("minutes", { count: minutes }))),
        isCancelled && h("p", { class: "job-stop" }, t("do-not-make")),
        h("ul", {}, ticket.lines.map(line => h("li", {}, h("b", {}, count(line.quantity)), h("span", {}, line.name, line.note && h("em", {}, line.note))))),
        h("div", { class: "job-foot" }, h("small", {}, nameOf(ticket.waiterId)),
          h("button", { type: "button", class: isCancelled ? "danger" : "main", onclick: finish(ticket, true) }, t(isCancelled ? "understood" : "done"))));
    }

    function finished(ticket) {
      return h("div", { class: "row", "data-finished": ticket.number },
        h("div", {}, h("strong", {}, titleOf(ticket)), h("small", {}, ticket.kind === "Cancelled" && `${t("do-not-make")} · `, ticket.lines.map(l => `${count(l.quantity)} × ${l.name}`).join(" · "))),
        h("button", { type: "button", onclick: finish(ticket, false) }, t("bring-back")));
    }
  },
};

// How many of each dish, the most first. What was cancelled counts less only while it is sure that it was not made yet.
function toMake(tickets) {
  const totals = new Map();
  const change = (line, sign) => totals.set(line.name, (totals.get(line.name) ?? 0) + sign * toThousandths(line.quantity));
  const has = (ticket, line) => ticket.lines.some(other => other.name === line.name);
  for (const ticket of tickets.filter(k => k.kind !== "Cancelled" && !k.doneAt)) for (const line of ticket.lines) change(line, 1);
  for (const cancelled of tickets.filter(k => k.kind === "Cancelled")) {
    const before = tickets.filter(k => k.kind !== "Cancelled" && k.orderId === cancelled.orderId && k.number < cancelled.number);
    for (const line of cancelled.lines) {
      const sent = before.filter(ticket => has(ticket, line));
      if (sent.length > 0 && sent.every(ticket => !ticket.doneAt)) change(line, -1);
    }
  }

  return [...totals].filter(([, quantity]) => quantity > 0).sort(([a, x], [b, y]) => y - x || a.localeCompare(b));
}

const titleOf = ({ guests }) => guests.table ? t("table", { name: guests.table }) : [t(guests.channel), guests.customer].filter(part => part).join(" · ");
