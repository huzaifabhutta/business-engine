// How far the kitchen is with each order. Kitchens that only print say nothing, because nobody can tell them "done".

import * as api from "../api.js";
import { h } from "../dom.js";
import { icon } from "../icons.js";
import { t } from "../words.js";
import { data, minutesSince, newestOnly } from "./data.js";

// Nobody tells the program when the food was brought to the table.
const readyMinutes = 15;
let tickets = [];

export const readCooking = newestOnly(
  async () => (await Promise.all(data.places.filter(p => p.isActive && p.hasScreen).map(p => api.ask("restaurant.ListKitchenTickets", { placeId: p.placeId })))).flat(),
  answer => { tickets = answer.filter(ticket => ticket.kind !== "Cancelled"); });

export const changesCooking = type => type === null || type.startsWith("order.") || type === "restaurant.save-place" || type === "restaurant.finish-kitchen-ticket";

function stateOf(orders) {
  const theirs = tickets.filter(ticket => orders.some(order => order.content.orderId === ticket.orderId));
  if (theirs.some(ticket => !ticket.doneAt)) return "cooking";
  return theirs.some(ticket => minutesSince(ticket.doneAt) < readyMinutes) ? "ready" : null;
}

export function cookingSign(orders) {
  const state = stateOf(orders);
  return state && h("span", { class: `sign ${state}` }, icon(state === "ready" ? "ready" : "kitchen"), t(state));
}
