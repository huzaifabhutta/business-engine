// An order with changes that are not saved yet. Only the changes are kept, never a copy of the whole order. When someone else
// was faster, they are put on top of the newer order, so nobody's items are lost.

import * as api from "../../shared/api.js";
import { addQuantities } from "../../shared/amounts.js";
import { data, extrasOf, findOrder, readOrders } from "./data.js";

const drafts = new Map((api.recall("drafts") ?? []).map(d => [d.orderId, d]));

export const draftsOfTable = tableId => [...drafts.values()].filter(d => hasChanges(d) && d.isNew && d.attributes.table === tableId);
export const newDrafts = () => [...drafts.values()].filter(d => hasChanges(d) && d.isNew && !d.attributes.table);

export function createDraft(channel, attributes = {}, fulfilment = {}) {
  const draft = {
    orderId: api.newId(), isNew: true, channel, attributes, added: [], edited: {},
    fulfilment: { method: "Immediate", contactId: null, address: null, promisedAt: null, ...fulfilment },
  };
  drafts.set(draft.orderId, draft);
  return draft;
}

// Null when the order is neither open nor just being written.
export function findDraft(orderId) {
  if (drafts.has(orderId)) return drafts.get(orderId);
  if (!findOrder(orderId)) return null;
  const draft = { orderId, isNew: false, attributes: {}, added: [], edited: {} };
  drafts.set(orderId, draft);
  return draft;
}

export const hasChanges = draft => draft.added.length > 0 || Object.keys(draft.edited).length > 0 || (!draft.isNew && Object.keys(draft.attributes).length > 0);

export function keepDrafts() {
  for (const [id, draft] of drafts) if (!hasChanges(draft) && !draft.isOpen) drafts.delete(id);
  api.keep("drafts", [...drafts.values()].filter(hasChanges).map(({ isOpen, isLeaving, ...draft }) => draft));
}

export function dropDraft(draft) {
  drafts.delete(draft.orderId);
  keepDrafts();
}

export function linesOf(draft) {
  const saved = findOrder(draft.orderId)?.content.lines ?? [];
  const known = new Set(saved.map(l => l.lineId));
  // A line is in both when it was saved, but the answer got lost. What the person sees and changes is the added one.
  const added = new Map(draft.added.map(l => [l.lineId, l]));
  return [
    ...saved.filter(l => draft.edited[l.lineId] !== null).map(l => added.get(l.lineId) ?? { ...l, ...draft.edited[l.lineId] }),
    ...draft.added.filter(l => !known.has(l.lineId)).map(l => ({ ...l, isNew: true })),
  ];
}

export function attributesOf(draft) {
  return { ...findOrder(draft.orderId)?.content.attributes, ...draft.attributes };
}

export function createLine(dish, size, extras, quantity, note) {
  const attributes = {};
  if (extras.length) attributes.extras = extras.map(e => e.extraId).join(",");
  if (note) attributes.note = note;
  const paisa = [size, ...extras].reduce((sum, part) => sum + Math.round(Number(part.price) * 100), 0);
  return {
    lineId: api.newId(), itemId: dish.itemId, variantId: size.sizeId, stockTag: null,
    name: [dish.name, size.name, ...extras.map(e => e.name)].filter(part => part).join(", "),
    quantity: String(quantity), unitPrice: (paisa / 100).toFixed(2), discount: "0.00", taxCategory: dish.taxCategory,
    attributes: Object.keys(attributes).length ? attributes : null,
  };
}

export function addLine(draft, line) {
  const same = draft.added.find(l => l.variantId === line.variantId && l.unitPrice === line.unitPrice && l.name === line.name
    && extrasOf(l).join() === extrasOf(line).join() && (l.attributes?.note ?? "") === (line.attributes?.note ?? ""));
  if (same) same.quantity = addQuantities(same.quantity, line.quantity);
  else draft.added.push(line);
  keepDrafts();
}

export function changeLine(draft, lineId, change) {
  const added = draft.added.find(l => l.lineId === lineId);
  if (added) Object.assign(added, change);
  else draft.edited[lineId] = { ...draft.edited[lineId], ...change };
  keepDrafts();
}

export function removeLine(draft, lineId) {
  if (draft.added.some(l => l.lineId === lineId)) draft.added = draft.added.filter(l => l.lineId !== lineId);
  else draft.edited[lineId] = null;
  keepDrafts();
}

// Returns whether someone else had changed the order in the meantime. The reason is for taking off what was already started.
export async function save(draft, send = api.send, reason = null) {
  for (let isMerged = false, attempt = 0; ; attempt++) {
    const saved = findOrder(draft.orderId);
    if (!saved && !draft.isNew) throw new Gone();
    const sent = structuredClone({ added: draft.added, edited: draft.edited, attributes: draft.attributes });
    try {
      if (saved) await send("ChangeOrder", { order: contentOf(draft, saved), basedOn: saved.version, reason });
      else await send("PlaceOrder", { order: contentOf(draft, null) });

      // The list comes first, so that a saved order is never missing from it. If it does not come, saving again is safe.
      await readOrders();
      forgetSent(draft, sent);
      keepDrafts();
      return isMerged;
    } catch (problem) {
      const isBehind = problem.code === "order.changed-meanwhile" || problem.code === "order.exists" || problem.code === "order.finished";
      if (!isBehind || attempt === 5) throw problem;
      await readOrders();
      if (!findOrder(draft.orderId)) throw new Gone();
      isMerged ||= problem.code === "order.changed-meanwhile";
      forgetMissing(draft);
    }
  }
}

export class Gone extends Error {}

// People go on working while an order is being saved. Only what was sent is saved, and the rest is still a change.
function forgetSent(draft, sent) {
  const isSame = (a, b) => JSON.stringify(a) === JSON.stringify(b);
  const now = new Map(draft.added.map(l => [l.lineId, l]));
  const sentIds = new Set(sent.added.map(l => l.lineId));
  const left = (all, gone) => Object.fromEntries(Object.entries(all).filter(([key, value]) => !(key in gone && isSame(value, gone[key]))));

  draft.isNew = false;
  draft.edited = left(draft.edited, sent.edited);
  draft.attributes = left(draft.attributes, sent.attributes);
  for (const line of sent.added) {
    if (!now.has(line.lineId)) draft.edited[line.lineId] = null;
    else if (!isSame(now.get(line.lineId), line)) draft.edited[line.lineId] = now.get(line.lineId);
  }
  draft.added = draft.added.filter(l => !sentIds.has(l.lineId));
}

// What someone else removed stays removed.
function forgetMissing(draft) {
  const known = new Set(findOrder(draft.orderId).content.lines.map(l => l.lineId));
  for (const id of Object.keys(draft.edited)) if (!known.has(id)) delete draft.edited[id];
}

function contentOf(draft, saved) {
  const attributes = attributesOf(draft);
  if (!saved) attributes.waiter = api.person().userId;
  return {
    orderId: draft.orderId,
    channel: saved?.content.channel ?? draft.channel,
    lines: linesOf(draft).map(({ isNew, ...line }) => line),
    fulfilment: saved?.content.fulfilment ?? draft.fulfilment,
    advances: saved?.content.advances ?? [],
    attributes,
  };
}

export const titleData = draft => ({ table: data.tables.find(t => t.tableId === attributesOf(draft).table), customer: attributesOf(draft).customer });
