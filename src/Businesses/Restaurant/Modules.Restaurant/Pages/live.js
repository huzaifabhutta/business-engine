// What goes on in the restaurant at this moment, for the dashboard.

import { onSite } from "../../shared/api.js";
import { goTo, mayOpen } from "../../shared/applications.js";
import { t } from "../../shared/words.js";
import { changesCooking, LateMinutes, openTickets, readCooking } from "./cooking.js";
import { data, findOrder, hasDisplay, hasTables, isShown, isSoldOut, minutesSince, tablesOf, titleOf } from "./data.js";
import { openSoldOut } from "./sold-out.js";

// The tile counts all of them. A longer list would hide what else needs somebody.
const MostOrders = 5;

const guestsOf = ({ guests }) => guests.table ? t("table", { name: guests.table }) : guests.customer ?? t(guests.channel);
const isLate = ticket => minutesSince(ticket.sentAt) >= LateMinutes;

export const live = {
  concerns: type => changesCooking(type) || type.startsWith("restaurant.") || type === "item.availability",
  read: readCooking,

  tiles() {
    const occupied = new Set([...data.orders.flatMap(order => tablesOf(order.content.attributes)), ...data.paid.flatMap(paid => paid.tableIds)]);
    const tickets = openTickets();
    const late = tickets.filter(isLate).length;
    return [
      ...(hasTables() ? [{ name: t("live.tables"), value: t("live.of", { count: occupied.size, all: data.tables.length }), page: "tables" }] : []),
      ...(hasDisplay() ? [
        { name: t("live.tickets"), value: String(tickets.length), page: "kitchen" },
        { name: t("live.late", { minutes: LateMinutes }), value: String(late), isLate: late > 0, page: "kitchen" },
      ] : []),
    ];
  },

  attention() {
    const found = [];

    // An order can have a ticket in every kitchen. The oldest one says how long the guests have been waiting.
    const waiting = new Map();
    for (const ticket of openTickets().filter(isLate).sort((a, b) => a.sentAt.localeCompare(b.sentAt))) waiting.set(ticket.orderId, [...waiting.get(ticket.orderId) ?? [], ticket]);
    for (const [orderId, tickets] of [...waiting].slice(0, MostOrders)) {

      // Whoever has paid already waits as well.
      const order = findOrder(orderId);
      found.push({
        key: `late ${orderId}`, title: t("live.waiting", { place: order ? titleOf(order) : guestsOf(tickets[0]), minutes: minutesSince(tickets[0].sentAt) }),
        detail: tickets.flatMap(ticket => ticket.lines).map(line => `${line.quantity} ${line.name}`).join(", "), ...(order && mayOpen("order") && { action: t("show-order"), run: () => goTo("order", orderId) }),
      });
    }

    // What is only gone for today comes back by itself.
    const gone = data.dishes.filter(isShown).filter(dish => data.soldOut.some(s => s.itemId === dish.itemId && !s.until) && dish.sizes.some(size => isSoldOut(dish, size)));
    if (gone.length > 0) found.push({ key: "sold-out", title: t("live.unavailable", { count: gone.length }), detail: gone.map(dish => dish.name).join(", "), ...(onSite() && { action: t("live.update"), run: openSoldOut }) });
    return found;
  },
};
