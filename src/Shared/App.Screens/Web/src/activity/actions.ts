// The groups in which people look for something. Whatever the program does by itself is in none of them.

import { isKnown, t, type Word } from "../shared/words";

const groups = {
  voids: ["order.reduced", "order.cancelled", "sale.returned", "invoice.cancelled"],
  discounts: ["discount.given", "discount.approved", "price.lowered", "owners.asked", "owners.answered", "owners.withdrawn"],
  payments: ["sale.completed", "invoice.issued", "invoice.paid", "receipt.issued", "receipt.copied-online"],
  orders: ["order.placed", "order.changed", "order.moved", "order.split", "order.joined", "request.added", "request.answered", "request.withdrawn", "call.added", "call.ended", "calls.ended"],
  cash: [
    "cash.moved", "cash.offered", "cash.received", "drawer.opened", "day.closed", "settlement.entered", "settlement.imported", "settlement.terms-saved", "settlement.matched", "settlement.match-undone", "settlement.set-aside",
    "settlement.brought-back",
  ],
  customers: ["customer.paid", "customer.slip-issued", "customer.limit-changed", "contact.saved"],
  items: ["item.saved", "items.saved", "item.availability", "item.described", "item.picture-changed", "stock.changed"],
  staff: [
    "staff.saved", "staff.removed", "staff.permissions-changed", "staff.pin-changed", "staff.sign-in", "staff.sign-out", "online.invited", "online.joined", "online.sign-in", "support.allowed",
    "support.visited", "support.ended",
  ],
  settings: [
    "settings.applied", "settings.profile-saved", "settings.receipt-saved", "page.arranged", "settings.tax-rates-changed", "module.switched", "part.switched", "tax.connection-saved", "tax.went-live",
    "tax.number-entered", "tax.sent-again",
  ],
  devices: [
    "device.approved", "device.blocked", "network.shared", "printers.saved", "printer.tested", "backup.asked", "testing.opened", "site.set-up", "business.registered", "site.added", "connection.code-created", "connection.made", "licence.paid", "licence.stopped", "licence.continued", "site.access-renewed", "site.continued",
    "site.records-recovered", "licence.asked", "licence.renewed",
  ],
};

export type Group = keyof typeof groups;
export type GroupActions = Partial<Record<Group, string[]>>;

export const groupNames = Object.keys(groups) as Group[];
export const isGroup = (name: string | undefined): name is Group => groupNames.some(group => group === name);

/** "added" is what a kind of business does. Without a group, it is everything that people do. */
export const actionsOf = (group: Group | null, added: GroupActions): string[] =>
  (group ? [group] : groupNames).flatMap(name => [...groups[name], ...added[name] ?? []]);

export const actionName = (action: string): string => isKnown(`action.${action}`) ? t(`action.${action}` as Word) : action;
