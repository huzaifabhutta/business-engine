// What a table tells before somebody opens it.

import * as api from "@pages/shared/api.js";
import { nameOf } from "@pages/shared/names.js";
import { stateOf } from "../../Pages/cooking.js";
import { data, minutesSince, ordersOfTable, totalOf } from "../../Pages/data.js";
import { draftsOfTable } from "../../Pages/draft.js";
import { t, type Area, type RoomPart, type Table } from "../connection";

export type Cooking = "cooking" | "late" | "ready";

export interface TableState {
  isTaken: boolean;

  /** Something was typed for new guests there, and not sent. */
  isUnsaved: boolean;
  isMine: boolean;
  cooking: Cooking | null;
  orders: number;
  total: number;
  minutes: number;
  waiter: string;
}

interface Order { placedAt: string; content: { lines: unknown[]; attributes?: Record<string, string> | null } }

export function describe(table: Table): TableState {
  const orders = ordersOfTable(table.tableId) as Order[];
  const isUnsaved = draftsOfTable(table.tableId).length > 0;
  const me = api.person()?.userId;
  const [first] = orders;
  return {
    isTaken: orders.length > 0,
    isUnsaved,
    isMine: isUnsaved || orders.some(o => o.content.attributes?.waiter === me),
    cooking: stateOf(orders) as Cooking | null,
    orders: orders.length,
    total: orders.reduce((sum, o) => sum + (totalOf(o.content.lines) as number), 0),
    minutes: first ? minutesSince(first.placedAt) as number : 0,

    // Nobody of the staff wrote down what guests ordered themselves.
    waiter: first ? nameOf(first.content.attributes?.waiter) ?? t("by-guest") : "",
  };
}

/** A table that was taken off the plan is still shown while guests sit there. */
export const shownTables = (): Table[] => (data.tables as Table[]).filter(table => table.isActive || ordersOfTable(table.tableId).length > 0);
export const areas = (): Area[] => data.areas;
export const partsOf = (area: Area): RoomPart[] => (data.parts as RoomPart[]).filter(part => part.areaId === area.areaId);
