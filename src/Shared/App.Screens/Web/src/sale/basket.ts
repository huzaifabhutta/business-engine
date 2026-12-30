// What somebody is buying at this device. It stays while other pages are open, and after the browser was closed by mistake.

import { useSyncExternalStore } from "react";
import * as api from "../../../Pages/shared/api.js";
import { fromPaisa } from "../../../Pages/shared/amounts.js";
import { newId, person } from "../shared/engine";

export interface BasketLine {
  lineId: string;
  itemId: string;
  variantId: string | null;
  optionIds: string[];
  name: string;
  quantity: number;

  /** For one, with options, in paisa. */
  price: number;
}

export interface Basket {
  userId: string | undefined;

  /** The same one until it is paid. If the answer to a payment got lost, the sale is found again and not made twice. */
  saleId: string;
  lines: BasketLine[];
}

const Name = "sale";
const empty = (): Basket => ({ userId: person()?.userId, saleId: newId(), lines: [] });
const listeners = new Set<() => void>();
let basket: Basket | null = null;

function read(): Basket {
  basket ??= api.recall(Name) as Basket | null ?? empty();

  // Someone else begins with nothing.
  if (basket.userId !== person()?.userId) basket = empty();
  return basket;
}

function write(next: Basket): void {
  basket = next;
  api.keep(Name, next.lines.length > 0 ? next : null);
  for (const listener of listeners) listener();
}

export const useBasket = (): Basket => useSyncExternalStore(whenChanged => {
  listeners.add(whenChanged);
  return () => void listeners.delete(whenChanged);
}, read);

/** One more of the same is counted in the same line. */
export function add(line: Omit<BasketLine, "lineId">): void {
  const now = read();
  const isSame = (l: BasketLine) => l.itemId === line.itemId && l.variantId === line.variantId && l.price === line.price && l.optionIds.join() === line.optionIds.join();
  const same = now.lines.find(isSame);
  write({ ...now, lines: same ? now.lines.map(l => l === same ? { ...l, quantity: l.quantity + line.quantity } : l) : [...now.lines, { ...line, lineId: newId() }] });
}

/** With nothing left of it, the line goes. */
export function step(lineId: string, by: number): void {
  const now = read();
  write({ ...now, lines: now.lines.map(l => l.lineId === lineId ? { ...l, quantity: l.quantity + by } : l).filter(l => l.quantity > 0) });
}

export function setPrices(priceOf: (line: BasketLine) => number | null): void {
  const now = read();
  write({ ...now, lines: now.lines.flatMap(l => { const price = priceOf(l); return price === null ? [] : [{ ...l, price }]; }) });
}

export const clear = (): void => write(empty());

export const totalOf = (lines: BasketLine[]): number => lines.reduce((sum, l) => sum + l.price * l.quantity, 0);

/** For the engine, which makes the lines of the sale from it. */
export const choiceOf = ({ lineId, itemId, variantId, optionIds, quantity, price }: BasketLine) =>
  ({ lineId, choice: { itemId, variantId, optionIds, quantity: String(quantity), note: null, price: fromPaisa(price) } });
