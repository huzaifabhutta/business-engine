// One order in the hand of a waiter: what is sent, what is not sent yet, and how far the kitchen is.

import { useEffect, useState } from "react";
import type { Answer, Site } from "@screens/shared/engine";
import { say, sayProblem } from "@screens/shared/messages";
import type { Queries } from "@generated/restaurant";
import { finishedTickets, LateMinutes, openTickets } from "../../Pages/cooking.js";
import { data, findOrder, hasDisplay, minutesSince, placeOf, start, tablesOf } from "../../Pages/data.js";
import { attributesOf, dropDraft, findDraft, Gone, hasChanges, linesOf } from "../../Pages/draft.js";
import { type Item, type Place, type Table, t } from "../connection";
import { useFloor } from "../floor/useFloor";

export type OpenOrder = Answer<"ListOpenOrders">[number];
export type Ticket = Queries["restaurant.ListUnservedTickets"]["gives"][number];

/** A line with "isNew" was not sent yet. */
export type Line = OpenOrder["content"]["lines"][number] & { isNew?: boolean };

export interface Draft {
  orderId: string;
  isNew: boolean;
  channel?: string;
  attributes: Record<string, string>;
  added: Line[];
  edited: Record<string, Partial<Line> | null>;
  fulfilment?: { address?: string | null };
  isOpen?: boolean;

  /** We end it ourselves, so nobody has to be told that it is gone. */
  isLeaving?: boolean;
}

export type Cooking = "cooking" | "late" | "ready" | "served";

export const siteNow = (): Site => data.site as unknown as Site;

export const goTo = (...parts: string[]): void => { location.hash = `#/${parts.join("/")}`; };
export const goHome = (): void => goTo(start());

/** The order of a page, which is drawn again after each change. Without one, or after it was paid somewhere else, the page is left. */
export function useOrder(orderId: string): { draft: Draft | null; order: OpenOrder | undefined; draw: () => void } {
  const [draft] = useState(() => findDraft(orderId) as Draft | null);
  useEffect(() => {
    if (!draft) return;

    // Whatever is open is not cleared away, also if nothing was typed yet.
    draft.isOpen = true;
    return () => { draft.isOpen = false; };
  }, [draft]);
  const draw = useFloor();
  const order = findOrder(orderId) as OpenOrder | undefined;
  const isGone = !draft || (!draft.isNew && !order);
  useEffect(() => {
    if (!isGone || draft?.isLeaving) return;
    if (draft) leaveGone(draft);
    location.replace(`#/${start()}`);
  }, [isGone, draft]);
  return { draft: isGone ? null : draft, order, draw };
}

function leaveGone(draft: Draft): void {
  say(t(hasChanges(draft) ? "order-gone-unsaved" : "order-gone"), "bad");
  dropDraft(draft);
}

/** Says what went wrong. An order that is gone is left. */
export function sayOrderProblem(draft: Draft, problem: unknown): void {
  if (!(problem instanceof Gone)) { sayProblem(problem); return; }
  leaveGone(draft);
  goHome();
}

export const linesIn = (draft: Draft): Line[] => linesOf(draft);
export const attributesIn = (draft: Draft): Record<string, string> => attributesOf(draft);

/** "4 + 5" for guests at two tables, and nothing without a table. */
export const tableNames = (attributes: Record<string, string> | null | undefined): string =>
  (tablesOf(attributes) as string[]).map(id => (data.tables as Table[]).find(table => table.tableId === id)?.name).filter(name => name).join(" + ");

/** What everybody calls it. */
export function titleIn(draft: Draft): string {
  const attributes = attributesIn(draft);
  const names = tableNames(attributes);
  const channel = (findOrder(draft.orderId) as OpenOrder | undefined)?.content.channel ?? draft.channel ?? "dine-in";
  return names ? t("table", { name: names }) : attributes.customer ?? t(channel as "dine-in");
}

export const itemOf = (itemId: string): Item | undefined => data.items.get(itemId) && (data.dishes as Item[]).find(dish => dish.itemId === itemId);

const isOf = ({ orderId }: { orderId: string }) => (ticket: Ticket) => ticket.orderId === orderId;
export const readyOf = (order: { orderId: string }): Ticket[] => (finishedTickets() as Ticket[]).filter(isOf(order));
const openOf = (order: { orderId: string }): Ticket[] => (openTickets() as Ticket[]).filter(isOf(order));
const isLate = ({ sentAt }: Ticket): boolean => minutesSince(sentAt) >= LateMinutes;

/** What needs the waiter first: food that is late, then food that stands there. */
export function cookingOf(order: { orderId: string }): Cooking | null {
  const open = openOf(order);
  return open.some(isLate) ? "late" : readyOf(order).length > 0 ? "ready" : open.length > 0 ? "cooking" : null;
}

/** How far one line is. Nothing if nobody can know it, because its station only prints. */
export function cookingOfLine(order: { orderId: string }, line: Line): Cooking | null {
  const has = (ticket: Ticket) => ticket.lines.some(one => one.name === line.name && (one.note ?? "") === (line.attributes?.note ?? ""));
  const open = openOf(order).find(has);
  if (open) return isLate(open) ? "late" : "cooking";
  if (readyOf(order).some(has)) return "ready";
  const station = placeOf(itemOf(line.itemId)?.groupId) as Place | undefined;
  return hasDisplay() && station?.isActive && station.hasScreen ? "served" : null;
}
