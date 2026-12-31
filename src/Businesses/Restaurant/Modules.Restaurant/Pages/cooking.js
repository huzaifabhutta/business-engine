// How far the kitchen is with each order. Kitchens that only print say nothing, because nobody can tell them "done".

import * as api from "../../shared/api.js";
import { h } from "../../shared/dom.js";
import { icon } from "../../shared/icons.js";
import { t } from "../../shared/words.js";
import { data, hasDisplay, minutesSince, newestOnly } from "./data.js";

// Not everybody tells the program when the food was brought to the table.
const readyMinutes = 15;

// From here on, guests ask where their food is.
export const LateMinutes = 30;
let tickets = [];

export const readCooking = newestOnly(
  async () => hasDisplay() ? api.ask("restaurant.ListUnservedTickets") : [],
  answer => { tickets = answer; });

/** What the kitchens still have to make. */
export const openTickets = () => tickets.filter(ticket => !ticket.doneAt);

/** What is finished and was not brought to the guests. */
export const finishedTickets = () => tickets.filter(ticket => ticket.doneAt);

export const changesCooking = type => type === null || type.startsWith("order.") || ["restaurant.save-place", "restaurant.finish-kitchen-ticket", "restaurant.serve-tickets"].includes(type);

export function stateOf(orders) {
  const theirs = tickets.filter(ticket => orders.some(order => order.content.orderId === ticket.orderId));
  const open = theirs.filter(ticket => !ticket.doneAt);
  if (open.some(ticket => minutesSince(ticket.sentAt) >= LateMinutes)) return "late";
  if (open.length > 0) return "cooking";
  return theirs.some(ticket => minutesSince(ticket.doneAt) < readyMinutes) ? "ready" : null;
}

// The word is always there too, because not everybody sees the difference between the colours.
export function cookingSign(state) {
  return state && h("span", { class: `sign ${state}` }, icon(state === "ready" ? "ready" : "kitchen"), t(state));
}
