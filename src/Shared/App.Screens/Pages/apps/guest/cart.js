// What the guest has chosen, and not sent yet. It is kept for this code, so that nothing is lost when the phone was put away.

import { fromPaisa, toPaisa } from "../../shared/amounts.js";
import { ask, code, NoConnection } from "./api.js";
import { keep, kept } from "./memory.js";

const MostOfOne = 99;

let lines = [];

// An order without an answer. Nobody knows whether it arrived, so exactly this one is sent again, and nothing in it can change.
let sending = null;

export function openCart() {
  const saved = kept("cart");
  if (saved?.code === code()) [lines, sending] = [saved.lines, saved.sending];
}

const save = () => keep("cart", { code: code(), lines, sending });

export const isSending = () => sending !== null;

export const priceOf = (variant, options) => options.reduce((sum, option) => sum + toPaisa(option.price), toPaisa(variant.price));

// Of all sizes together.
export const countOf = itemId => lines.filter(line => line.itemId === itemId).reduce((sum, line) => sum + line.quantity, 0);

const nameOf = (entry, variant, options) => [entry.name, variant.name, ...options.map(o => o.name)].filter(Boolean).join(", ");

export function addToCart(entry, variant, options, quantity, note) {
  const optionIds = options.map(o => o.optionId);
  const same = lines.find(l => l.itemId === entry.itemId && l.variantId === variant.variantId && l.note === note && l.optionIds.join() === optionIds.join());
  if (same) same.quantity = Math.min(MostOfOne, same.quantity + quantity);
  else lines.push({ itemId: entry.itemId, variantId: variant.variantId, optionIds, quantity, note, price: fromPaisa(priceOf(variant, options)), name: nameOf(entry, variant, options) });
  save();
}

export function changeQuantity(line, by) {
  if (sending) return;
  line.quantity = Math.min(MostOfOne, line.quantity + by);
  if (line.quantity < 1) lines.splice(lines.indexOf(line), 1);
  save();
}

// Each line with what the offer says about it now.
export function readCart(offer) {
  return lines.map(line => {
    const entry = offer.catalog.entries.find(e => e.itemId === line.itemId);
    const variant = entry?.variants.find(v => v.variantId === line.variantId);
    const options = line.optionIds.map(id => entry?.options.find(o => o.optionId === id));
    if (!variant || variant.isSoldOut || options.some(o => !o)) return { line, name: line.name, isGone: true, paisa: 0 };
    const price = priceOf(variant, options);
    return { line, name: nameOf(entry, variant, options), price, hasNewPrice: fromPaisa(price) !== line.price, paisa: price * line.quantity };
  });
}

/** What the cloud needs to know, with the prices of now. */
export const choicesOf = offer => readCart(offer).map(({ line: { itemId, variantId, optionIds, quantity, note }, price }) => ({ itemId, variantId, optionIds, quantity, note, price: fromPaisa(price) }));

// The guest has seen the prices of now, because they stand beside the button.
export function prepare(offer) {
  for (const { line, price } of readCart(offer)) line.price = fromPaisa(price);
  sending = {
    attempt: crypto.randomUUID?.() ?? createId(),
    choices: choicesOf(offer),
  };
  save();
}

// Gives the new state, or null while there is no connection.
export async function send() {
  try {
    const state = await ask("order", sending);
    [lines, sending] = [[], null];
    save();
    return state;
  } catch (problem) {
    // Whoever has to wait may have been heard the first time.
    if (problem instanceof NoConnection || problem.code === "request.too-many") return null;
    sending = null;
    save();
    throw problem;
  }
}

function createId() {
  const hex = Array.from(crypto.getRandomValues(new Uint8Array(16)), byte => byte.toString(16).padStart(2, "0")).join("");
  return hex.replace(/^(.{8})(.{4})(.{4})(.{4})(.{12})$/, "$1-$2-$3-$4-$5");
}
