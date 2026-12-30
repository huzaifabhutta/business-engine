import { toPaisa } from "../../../Pages/shared/amounts.js";
import { type Answer, ask } from "../shared/engine";
import type { BasketLine } from "./basket";

export type Entry = Answer<"ReadCatalog">["entries"][number] & { code: string };
export type Variant = Entry["variants"][number];
export type Option = Entry["options"][number];

export interface Offer {
  groups: Answer<"ReadCatalog">["groups"];
  entries: Entry[];
}

/** What can be sold now, with the codes that a scanner reads. */
export async function readOffer(): Promise<Offer> {
  const [{ groups, entries }, items] = await Promise.all([ask("ReadCatalog"), ask("ListItems")]);
  const codes = new Map(items.map(i => [i.itemId, i.code]));
  return { groups, entries: entries.map(e => ({ ...e, code: codes.get(e.itemId) ?? "" })) };
}

export const paisa = (amount: string): number => toPaisa(amount) ?? 0;

export const priceOf = (variant: Variant, options: Option[]): number => paisa(variant.price) + options.reduce((sum, o) => sum + paisa(o.price), 0);

export const nameOf = (entry: Entry, variant: Variant, options: Option[]): string => [entry.name, variant.name, ...options.map(o => o.name)].filter(part => part).join(", ");

export const isGone = (entry: Entry): boolean => entry.variants.every(v => v.isSoldOut);

/** The price of now for something that was chosen earlier, or null if it is no longer sold like this. */
export function priceNow(offer: Offer, line: BasketLine): number | null {
  const entry = offer.entries.find(e => e.itemId === line.itemId);
  const variant = entry?.variants.find(v => v.variantId === line.variantId);
  const options = entry?.options.filter(o => line.optionIds.includes(o.optionId)) ?? [];
  return variant && options.length === line.optionIds.length ? priceOf(variant, options) : null;
}

/** Every word has to be somewhere in the code or the name. */
export function find({ entries }: Offer, text: string): Entry[] {
  const words = text.toLowerCase().split(/\s+/).filter(word => word);
  return entries.filter(e => words.every(word => [e.code, e.name, ...e.variants.map(v => v.name ?? "")].join(" ").toLowerCase().includes(word)));
}
