// What a kitchen or bar has to stop, and then what it has to make, the oldest first.

import * as api from "../api.js";
import { count } from "../amounts.js";
import { action, h, say, show } from "../dom.js";
import { explain, t } from "../words.js";
import { data, minutesSince, nameOf, newestOnly } from "./data.js";
import { soldOutButton } from "./sold-out.js";

const problem = error => say(explain(error), "bad");
const screens = () => data.places.filter(p => p.isActive && p.hasScreen);

export const kitchenPage = {
  name: "kitchen",
  title: "kitchen",
  open(page) {
    let shown = { placeId: null, tickets: [] };

    // Each screen hangs in one place, so it remembers which.
    const place = () => screens().find(p => p.placeId === api.recall("place")) ?? screens()[0];
    const read = newestOnly(async () => {
      const placeId = place()?.placeId ?? null;
      return { placeId, tickets: placeId ? await api.ask("restaurant.ListKitchenTickets", { placeId }) : [] };
    }, answer => { shown = answer; });
    const refresh = () => read().then(render, problem);

    render();
    refresh();
    const clock = setInterval(render, 20000);
    return {
      update(type) {
        if (type === "item.availability") render();
        if (type === null || type.startsWith("order.") || type === "restaurant.save-place" || type === "restaurant.finish-kitchen-ticket") refresh();
      },
      close() { clearInterval(clock); },
    };

    function render() {
      const here = place();
      if (!here) return show(page, h("p", { class: "empty" }, t("no-places")));
      const tickets = shown.placeId === here.placeId ? shown.tickets : [];
      const done = tickets.filter(k => k.doneAt);

      // What must stop comes first. At the end of a long list, it would be seen when the dish is already made.
      const open = tickets.filter(k => !k.doneAt).sort((a, b) => (b.kind === "Cancelled") - (a.kind === "Cancelled"));
      show(page,
        screens().length > 1 && h("div", { class: "groups" }, screens().map(p =>
          h("button", { type: "button", "aria-pressed": p === here ? "true" : "false", onclick: () => { api.keep("place", p.placeId); render(); refresh(); } }, p.name))),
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
      return h("article", { class: isCancelled ? "job cancelled" : "job", "data-ticket": ticket.number },
        h("div", { class: "job-head" }, h("h2", {}, titleOf(ticket)), h("span", {}, t("minutes", { count: minutesSince(ticket.sentAt) }))),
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

const titleOf = ({ guests }) => guests.table ? t("table", { name: guests.table }) : [t(guests.channel), guests.customer].filter(part => part).join(" · ");
