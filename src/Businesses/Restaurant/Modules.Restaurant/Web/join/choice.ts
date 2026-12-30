// Which tables and orders somebody puts together, and what is sent for it.

import * as api from "@pages/shared/api.js";
import { data, findOrder, ordersOfTable, readOrders, tablesOf } from "../../Pages/data.js";
import { createDraft, dropDraft, findDraft, hasChanges, save } from "../../Pages/draft.js";
import type { Table } from "../connection";

export interface Order { version: number; placedAt: string; content: { orderId: string; channel: string; lines: unknown[]; attributes?: Record<string, string> | null } }

export const orderOf = (orderId: string | null): Order | null => orderId ? findOrder(orderId) as Order | undefined ?? null : null;
export const ownTables = (order: Order | null): string[] => tablesOf(order?.content.attributes);
export const ordersAt = (tableId: string): Order[] => ordersOfTable(tableId);
const plan = (): Table[] => data.tables;

/** In the order of the plan, so that everybody calls them the same: "4 + 5" and never "5 + 4". */
const sorted = (ids: Iterable<string>): string[] => {
  const all = new Set(ids);
  return plan().map(t => t.tableId).filter(id => all.has(id));
};

/** Guests at several tables come with all of them. In another area, somebody begins again, because tables there cannot stand beside these. */
export function toggle(chosen: string[], table: Table, order: Order | null): string[] {
  const own = ownTables(order);
  const group = own.includes(table.tableId) ? [table.tableId] : [table.tableId, ...ordersAt(table.tableId).flatMap(ownTables)];
  if (chosen.includes(table.tableId)) return chosen.filter(id => !group.includes(id));
  const isHere = chosen.length === 0 || plan().find(t => t.tableId === chosen[0])?.areaId === table.areaId;
  return sorted([...(isHere ? chosen : []), ...group]);
}

/** The orders that would become one with this one. A separate bill of the same guests stays separate. */
export function mergedWith(chosen: string[], order: Order | null, extra: string[]): Order[] {
  const own = new Set(ownTables(order));
  const found = [...chosen.flatMap(ordersAt).filter(o => !ownTables(o).some(id => own.has(id))), ...extra.map(orderOf).filter(o => o !== null)];
  return [...new Set(found)].filter(o => o !== order).sort((a, b) => a.placedAt.localeCompare(b.placedAt));
}

/** Somebody typed something for one of the orders that is not sent yet. */
export const isUnsaved = (orders: (Order | null)[]): boolean => orders.some(o => o && hasChanges(findDraft(o.content.orderId)));

/** Merges the orders and gives the tables to the one that stays. After a lost connection, doing it again goes on where it stopped. */
export async function putTogether(chosen: string[], order: Order | null, others: Order[]): Promise<string> {
  // An order for takeaway goes to the guests at the table, and not the other way round.
  const staying = ownTables(order).length > 0 ? order! : others.find(o => ownTables(o).length > 0) ?? order;
  if (!staying) return createDraft("dine-in", { table: chosen.join(",") }).orderId;
  const { orderId } = staying.content;
  for (const { content } of [order, ...others].filter(o => o !== null && o !== staying) as Order[]) {
    const [into, from] = [orderOf(orderId), orderOf(content.orderId)];
    if (!into || !from) continue;
    await api.send("JoinOrders", { intoOrderId: orderId, intoVersion: into.version, fromOrderId: content.orderId, fromVersion: from.version });
    await readOrders();
    dropDraft(findDraft(content.orderId) ?? { orderId: content.orderId });
  }
  if (chosen.length > 0 && chosen.join() !== ownTables(orderOf(orderId)).join()) {
    const draft = findDraft(orderId);
    draft.attributes.table = chosen.join(",");
    try { await save(draft); } catch (problem) { delete draft.attributes.table; throw problem; }
  }
  return orderId;
}
