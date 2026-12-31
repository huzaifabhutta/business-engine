// What a station still has to do, counted and sorted.

import { recall, keep } from "@pages/shared/api.js";
import { toThousandths } from "@pages/shared/amounts.js";
import type { Queries } from "@generated/restaurant";
import { LateMinutes } from "../../Pages/cooking.js";
import { minutesSince } from "../../Pages/data.js";
import { t } from "../connection";

export type Ticket = Queries["restaurant.ListKitchenTickets"]["gives"][number];
export type TicketLine = Ticket["lines"][number];

export const isCancelled = (ticket: Ticket): boolean => ticket.kind === "Cancelled";

// After how many minutes an order looks different, and the word for it. The longest first.
const ages = [{ from: LateMinutes, name: "late" }, { from: 15, name: "waiting" }] as const;

export const ageOf = (ticket: Ticket): "late" | "waiting" | undefined =>
  isCancelled(ticket) ? undefined : ages.find(age => minutesSince(ticket.sentAt) >= age.from)?.name;

/** What a screen remembers if it shows the orders of every station. No station has this ID. */
export const AllStations = "all";

/** What everybody calls the order, such as "Table 4" or "Takeaway · Ahmed". */
export const titleOf = ({ guests }: Ticket): string =>
  guests.table ? t("table", { name: guests.table }) : [t(guests.channel as "takeaway"), guests.customer].filter(part => part).join(" · ");

/** What must stop comes first. At the end of a long list, it would be seen when the dish is already made. */
export const openOnes = (tickets: Ticket[]): Ticket[] =>
  tickets.filter(ticket => !ticket.doneAt).sort((one, two) => Number(isCancelled(two)) - Number(isCancelled(one)));

const mostFinished = 20;
const endOf = ([first]: Ticket[]): string => first!.servedAt ?? first!.doneAt!;

/** What was finished or served last, the latest first. What was served together comes back together. */
export function finishedOnes(tickets: Ticket[]): Ticket[][] {
  const groups = new Map<string, Ticket[]>();
  for (const ticket of tickets.filter(one => one.doneAt)) {
    const key = ticket.servedAt && !isCancelled(ticket) ? `${ticket.orderId} ${ticket.servedAt}` : String(ticket.number);
    groups.set(key, [...groups.get(key) ?? [], ticket]);
  }

  return [...groups.values()].sort((one, two) => endOf(two).localeCompare(endOf(one))).slice(0, mostFinished);
}

/** The lines of a ticket that this screen crossed off. They are only known here, until the whole ticket is ready. */
export type Crossed = Record<string, number[]>;

const most = 200;
export const readCrossed = (): Crossed => (recall("crossed") as Crossed | null) ?? {};
export const isCrossed = (crossed: Crossed, ticket: Ticket, line: number): boolean => crossed[ticket.number]?.includes(line) ?? false;

export function keepCrossed(crossed: Crossed): Crossed {
  // The highest numbers are the newest tickets. Old ones that nobody finished do not stay for ever.
  const kept = Object.fromEntries(Object.entries(crossed).filter(([, lines]) => lines.length > 0).slice(-most));
  keep("crossed", kept);
  return kept;
}

/** How many of each dish, the most first. What was cancelled counts less only while it is sure that it was not made yet. */
export function totalsOf(tickets: Ticket[], crossed: Crossed): { line: TicketLine; quantity: number }[] {
  const totals = new Map<string, { line: TicketLine; quantity: number }>();
  const change = (line: TicketLine, sign: 1 | -1) => totals.set(line.name, { line, quantity: (totals.get(line.name)?.quantity ?? 0) + sign * (toThousandths(line.quantity) ?? 0) });
  for (const ticket of tickets.filter(one => !isCancelled(one) && !one.doneAt)) ticket.lines.forEach((line, i) => { if (!isCrossed(crossed, ticket, i)) change(line, 1); });
  for (const cancelled of tickets.filter(isCancelled)) {
    const before = tickets.filter(one => !isCancelled(one) && one.orderId === cancelled.orderId && one.number < cancelled.number);
    for (const line of cancelled.lines) {
      const places = before.flatMap(ticket => ticket.lines.flatMap((other, i) => other.name === line.name ? [{ ticket, i }] : []));
      if (places.length > 0 && places.every(({ ticket, i }) => !ticket.doneAt && !isCrossed(crossed, ticket, i))) change(line, -1);
    }
  }

  return [...totals.values()].filter(({ quantity }) => quantity > 0).sort((one, two) => two.quantity - one.quantity || one.line.name.localeCompare(two.line.name));
}

/** What belongs to the same guests, in the order in which it came. */
export function byOrder(tickets: Ticket[]): Ticket[][] {
  const orders = new Map<string, Ticket[]>();
  for (const ticket of tickets) orders.set(ticket.orderId, [...orders.get(ticket.orderId) ?? [], ticket]);
  return [...orders.values()];
}
