// What the restaurant screens show. It is read again when the engine says that something changed.

import * as api from "../../shared/api.js";
import { t } from "../../shared/words.js";
import { lineTotal, toPaisa } from "../../shared/amounts.js";

export const data = { site: null, orders: [], paid: [], areas: [], tables: [], parts: [], groups: [], dishes: [], extras: [], places: [], soldOut: [], items: new Map() };

// Parts that a restaurant can do without.
const isOn = part => data.site.parts.includes(part);
export const hasTables = () => isOn("restaurant.tables");
export const hasDisplay = () => isOn("restaurant.display");

/** Where somebody begins who sells: with the guests who are there, or at once with a new order. */
export const start = () => hasTables() ? "tables" : "new";

const tableChanges = ["restaurant.save-area", "restaurant.save-table", "restaurant.arrange-area"];

export async function refresh(type) {
  const everything = type === null;
  const work = [];

  // A kitchen, and whoever only looks at reports, may not read orders.
  const seesOrders = api.may("orders.take");
  if (seesOrders && (everything || type.startsWith("order."))) work.push(readOrders());
  if (seesOrders && (everything || type.startsWith("order.") || type === "restaurant.free-table")) work.push(readPaid());
  if (seesOrders && (everything || tableChanges.includes(type))) work.push(readTables());
  if (everything || type === "item.saved" || /^restaurant\.(import-menu|save-(dish|extra|menu-group))$/.test(type)) work.push(readMenu());
  if (everything || type === "restaurant.save-place") work.push(readPlaces());
  if (everything || type === "item.availability") work.push(readSoldOut());
  await Promise.all(work);
}

// Answers can overtake each other. One that was asked for earlier must not replace a newer one.
export function newestOnly(ask, use) {
  let [asked, used] = [0, 0];
  return async () => {
    const turn = ++asked;
    const answer = await ask();
    if (turn < used) return;
    used = turn;
    use(answer);
  };
}

export const readOrders = newestOnly(() => api.ask("ListOpenOrders"), orders => { data.orders = orders; });

// Guests who paid before their food came. Their order is closed, but they sit there.
const readPaid = newestOnly(async () => hasTables() ? api.ask("restaurant.ListPaidTables") : [], paid => { data.paid = paid.filter(one => one.tableIds.length > 0); });

const noTables = { areas: [], tables: [] };
const readTables = newestOnly(async () => hasTables() ? api.ask("restaurant.ListTables") : noTables, plan => { ({ areas: data.areas, tables: data.tables, parts: data.parts = [] } = plan); });

const readPlaces = newestOnly(() => api.ask("restaurant.ListPlaces"), places => { data.places = places; });

export const readSoldOut = newestOnly(() => api.ask("ListSoldOut"), soldOut => { data.soldOut = soldOut; });

const readMenu = newestOnly(() => Promise.all([api.ask("restaurant.ReadMenu"), api.ask("ListItems")]), ([menu, items]) => {
  data.items = new Map(items.map(i => [i.itemId, i]));
  data.groups = menu.groups;
  data.extras = menu.extras;
  data.dishes = menu.dishes.filter(d => data.items.has(d.itemId)).map(d => ({ ...d, ...data.items.get(d.itemId) }))
    .sort((a, b) => a.position - b.position || a.name.localeCompare(b.name));
});

export const findOrder = id => data.orders.find(o => o.content.orderId === id);
export const placeOf = groupId => data.places.find(p => p.groupIds.includes(groupId));
// Guests can sit at several tables that stand together. The first one leads.
export const tablesOf = attributes => attributes?.table ? attributes.table.split(",") : [];

export const paidAt = tableId => data.paid.filter(paid => paid.tableIds.includes(tableId));
export const ordersOfTable = id => data.orders.filter(o => tablesOf(o.content.attributes).includes(id));

// "Table 4 + 5", or null without a table.
export function placeName(attributes) {
  const names = tablesOf(attributes).map(id => data.tables.find(table => table.tableId === id)?.name).filter(name => name);
  return names.length ? t("table", { name: names.join(" + ") }) : null;
}

/** What everybody calls an order. */
export const titleOf = order => placeName(order.content.attributes) ?? order.content.attributes?.customer ?? t(order.content.channel);
// What the guests have to pay: with tax once the invoice is printed, and before it as the menu says.
export const amountOf = order => order.invoice ? toPaisa(order.invoice.due) : totalOf(order.content.lines);

/** How long the guests have been here, or have been waiting to pay. */
export const minutesOf = order => minutesSince(order.invoice?.issuedAt ?? order.placedAt);
export const totalOf = lines => lines.reduce((sum, line) => sum + lineTotal(line), 0);
export const minutesSince = time => Math.max(0, Math.floor((Date.now() - new Date(time)) / 60000));

export const extrasOf = line => (line.attributes?.extras ?? "").split(",").filter(id => id);

// All of it, or only this size. Something that is gone for today comes back by itself, also when nothing else happens.
export const isSoldOut = (dish, size) => Boolean(findSoldOut(dish) ?? findSoldOut(dish, size));

// What somebody marked: the whole dish, or exactly this size.
export const findSoldOut = (dish, size) => data.soldOut.find(s =>
  s.itemId === dish.itemId && (s.variantId ?? null) === (size?.sizeId ?? null) && (!s.until || new Date(s.until) > Date.now()));
export const isShown = dish => dish.isActive && data.groups.some(g => g.groupId === dish.groupId && g.isActive);
