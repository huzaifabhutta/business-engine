// What a table tells before somebody opens it.

import * as api from "@pages/shared/api.js";
import { nameOf } from "@pages/shared/names.js";
import { stateOf } from "../../Pages/cooking.js";
import { amountOf, data, minutesOf, minutesSince, ordersOfTable, paidAt, tablesOf } from "../../Pages/data.js";
import { type Link, linksOf } from "../join/links";
import { draftsOfTable } from "../../Pages/draft.js";
import { t, type Area, type RoomPart, type Table } from "../connection";

export type Cooking = "cooking" | "late" | "ready";

export interface TableState {
  isTaken: boolean;

  /** Everything is paid, and the guests still wait for food or eat it. */
  isPaid: boolean;

  /** The table that leads, if the guests also sit at others and this is not the first of them. */
  with: string | null;

  /** Something was typed for new guests there, and not sent. */
  isUnsaved: boolean;
  isMine: boolean;
  cooking: Cooking | null;
  orders: number;
  total: number;
  minutes: number;
  waiter: string;

  /** The guests have the invoice and have not paid it. */
  due: { amount: number; minutes: number } | null;
}

interface Paid { orderId: string; tableIds: string[]; waiterId: string | null; paidAt: string }
interface Order { placedAt: string; invoice?: { issuedAt: string } | null; content: { lines: unknown[]; attributes?: Record<string, string> | null } }

/** Food that waits comes before guests who wait to pay. */
export const toneOf = ({ cooking, due, isPaid }: TableState): string => cooking === "late" || cooking === "ready" ? cooking : due ? "due" : isPaid ? "paid" : cooking ?? "";

export function describe(table: Table): TableState {
  const orders = ordersOfTable(table.tableId) as Order[];
  const paid = paidAt(table.tableId) as Paid[];
  const isUnsaved = draftsOfTable(table.tableId).length > 0;
  const me = api.person()?.userId;
  const [first] = orders;
  const [longest, ...others] = orders.filter(o => o.invoice).toSorted((one, other) => one.invoice!.issuedAt.localeCompare(other.invoice!.issuedAt));
  return {
    isTaken: orders.length + paid.length > 0,
    isPaid: orders.length === 0 && paid.length > 0,
    with: leaderOf(first ? tablesOf(first.content.attributes) : paid[0]?.tableIds ?? [], table),
    isUnsaved,
    isMine: isUnsaved || orders.some(o => o.content.attributes?.waiter === me) || paid.some(one => one.waiterId === me),
    cooking: stateOf([...orders, ...paid.map(one => ({ content: one }))]) as Cooking | null,
    orders: orders.length,
    total: sumOf(orders),
    minutes: first ? minutesSince(first.placedAt) as number : paid[0] ? minutesSince(paid[0].paidAt) as number : 0,

    // Nobody of the staff wrote down what guests ordered themselves.
    waiter: first ?? paid[0] ? nameOf(first ? first.content.attributes?.waiter : paid[0]?.waiterId) ?? t("by-guest") : "",
    due: longest ? { amount: sumOf([longest, ...others]), minutes: minutesOf(longest) as number } : null,
  };
}

const sumOf = (orders: Order[]): number => orders.reduce((sum, order) => sum + (amountOf(order) as number), 0);

/** Null for the leading table itself. The other ones only point to it, so that nobody counts an amount twice. */
function leaderOf([lead]: string[], table: Table): string | null {
  return lead && lead !== table.tableId ? (data.tables as Table[]).find(one => one.tableId === lead)?.name ?? null : null;
}

/** The bars between the tables of each order in a room, except for those that somebody is choosing. */
export function linksIn(tables: Table[], except: string[] = []): (Link & { tone: string })[] {
  const places = new Set([...(data.orders as Order[]).map(o => tablesOf(o.content.attributes) as string[]), ...(data.paid as Paid[]).map(one => one.tableIds)].filter(ids => ids.length > 1).map(ids => ids.join()));
  return [...places].flatMap(joined => {
    const together = tables.filter(table => joined.split(",").includes(table.tableId) && !except.includes(table.tableId));
    return linksOf(together, tables).map(link => ({ ...link, tone: (together[0] && toneOf(describe(together[0]))) || "taken" }));
  });
}

/** A table that was taken off the plan is still shown while guests sit there. */
export const shownTables = (): Table[] => (data.tables as Table[]).filter(table => table.isActive || ordersOfTable(table.tableId).length + paidAt(table.tableId).length > 0);
export const areas = (): Area[] => data.areas;
export const partsOf = (area: Area): RoomPart[] => (data.parts as RoomPart[]).filter(part => part.areaId === area.areaId);
