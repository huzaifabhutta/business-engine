// Where the guests sit, and the orders that have no table.

import * as api from "../api.js";
import { rupees } from "../amounts.js";
import { action, field, h, openSheet, say, show } from "../dom.js";
import { explain, t } from "../words.js";
import { data, minutesSince, nameOf, ordersOfTable, totalOf } from "./data.js";
import { soldOutButton } from "./sold-out.js";
import { createDraft, draftsOfTable, keepDrafts, newDrafts } from "./draft.js";

const problem = error => say(explain(error), "bad");
const isOwner = () => api.person().role !== "Operator";

// Nobody of the staff wrote down what guests ordered themselves.
const waiterOf = order => nameOf(order.content.attributes?.waiter) ?? t("by-guest");
const goTo = orderId => { location.hash = `#/order/${orderId}`; };

export const floorPage = {
  name: "tables",
  title: "tables",
  open: page => keepFresh(page, () => {
    // A table that was taken off the plan is still shown while guests sit there.
    const areas = data.areas.map(area => ({ area, tables: data.tables.filter(table => table.areaId === area.areaId && (table.isActive || ordersOfTable(table.tableId).length)) }))
      .filter(a => a.tables.length);
    show(page, areas.length
      ? areas.map(({ area, tables }) => h("section", {}, h("h1", {}, area.name), h("div", { class: "tables" }, tables.map(card))))
      : h("p", { class: "empty" }, t("no-tables"), " ", isOwner() && t("no-tables-owner")),
      data.dishes.length > 0 && h("div", { class: "actions" }, soldOutButton()));
  }),
};

function card(table) {
  const orders = ordersOfTable(table.tableId);
  const isUnsaved = draftsOfTable(table.tableId).length > 0;
  const first = orders[0];
  return h("button", { type: "button", class: `table ${first ? "taken" : "free"}`, "data-table": table.name, onclick: () => openTable(table) },
    h("span", { class: "table-name" }, table.name),
    first
      ? [h("span", { class: "table-total" }, rupees(orders.reduce((sum, o) => sum + totalOf(o.content.lines), 0))),
        h("span", { class: "table-more" }, orders.length > 1 ? t("order-count", { count: orders.length }) : waiterOf(first), " · ",
          t("minutes", { count: minutesSince(first.placedAt) }))]
      : h("span", { class: "table-more" }, t("free"), " · ", t("seats", { count: table.seats })),
    isUnsaved && h("span", { class: "badge" }, t("not-sent")));
}

function openTable(table) {
  const orders = ordersOfTable(table.tableId);
  const unsaved = draftsOfTable(table.tableId);
  const startNew = () => goTo(createDraft("dine-in", { table: table.tableId }).orderId);
  if (orders.length + unsaved.length === 0) return startNew();
  if (orders.length + unsaved.length === 1) return goTo((orders[0]?.content ?? unsaved[0]).orderId);
  openSheet(t("table", { name: table.name }), close => {
    const choose = run => () => { close(); run(); };
    return h("div", { class: "choices" },
      orders.map(o => h("button", { type: "button", onclick: choose(() => goTo(o.content.orderId)) },
        h("strong", {}, rupees(totalOf(o.content.lines))), h("span", {}, waiterOf(o), " · ", t("minutes", { count: minutesSince(o.placedAt) })))),
      unsaved.map(d => h("button", { type: "button", onclick: choose(() => goTo(d.orderId)) }, h("strong", {}, t("not-sent")))));
  });
}

export const othersPage = {
  name: "others",
  title: "others",
  open: page => {
    const list = h("div", { class: "cards" });
    show(page, h("div", { class: "actions" },
      h("button", { type: "button", class: "main", onclick: startTakeaway }, t("new-takeaway")),
      h("button", { type: "button", class: "main", onclick: startPhone }, t("new-phone"))), list);
    return keepFresh(list, () => {
      const orders = data.orders.filter(o => !o.content.attributes?.table);
      const unsaved = newDrafts();
      show(list, orders.length + unsaved.length === 0 && h("p", { class: "empty" }, t("no-orders")),
        unsaved.map(d => h("button", { type: "button", class: "card", onclick: () => goTo(d.orderId) },
          h("strong", {}, d.attributes.customer ?? t(d.channel)), h("span", { class: "badge" }, t("not-sent")))),
        orders.map(o => h("button", { type: "button", class: "card", onclick: () => goTo(o.content.orderId) },
          h("strong", {}, o.content.attributes?.customer ?? t(o.content.channel)),
          h("span", {}, t(o.content.channel), o.content.fulfilment.method === "Delivery" && ` · ${t("delivery")}: ${o.content.fulfilment.address}`),
          h("span", { class: "card-foot" }, rupees(totalOf(o.content.lines)), " · ", t("minutes", { count: minutesSince(o.placedAt) })))));
    });
  },
};

function startTakeaway() {
  const name = h("input", { maxlength: 60, autocomplete: "off" });
  openSheet(t("new-takeaway"), close => h("form", { onsubmit: action(async () => {
    const draft = createDraft("takeaway", name.value.trim() ? { customer: name.value.trim() } : {});
    close();
    goTo(draft.orderId);
  }, problem) }, field(t("customer-name"), name), h("button", { class: "main" }, t("continue"))));
}

function startPhone() {
  let chosen = null;
  let timer = 0;
  const text = h("input", { required: true, maxlength: 60, autocomplete: "off", type: "search" });
  const found = h("div", { class: "choices" });
  const name = h("input", { maxlength: 60, autocomplete: "off" });
  const number = h("input", { maxlength: 20, autocomplete: "off", inputmode: "tel", dir: "ltr" });
  const address = h("input", { maxlength: 200, autocomplete: "off" });
  const isDelivery = h("input", { type: "radio", name: "method", value: "Delivery" });
  const isPickup = h("input", { type: "radio", name: "method", value: "Pickup", checked: true });
  const fields = h("div", { class: "fields", hidden: true }, field(t("name"), name), field(t("phone-number"), number));
  const where = field(t("address"), address);
  where.hidden = true;

  const choose = contact => {
    chosen = contact;
    name.value = contact?.name ?? (/\d{3}/.test(text.value) ? "" : text.value.trim());
    number.value = contact?.phone ?? (/\d{3}/.test(text.value) ? text.value.trim() : "");
    name.required = true;
    fields.hidden = false;
    show(found);
  };
  text.addEventListener("input", () => {
    clearTimeout(timer);
    timer = setTimeout(async () => {
      const typed = text.value;
      const contacts = typed.trim() ? await api.ask("FindContacts", { text: typed }).catch(() => []) : [];
      if (typed !== text.value) return;
      show(found, contacts.map(c => h("button", { type: "button", onclick: () => choose(c) }, h("strong", {}, c.name), h("span", { dir: "ltr" }, c.phone))),
        typed.trim().length > 2 && h("button", { type: "button", onclick: () => choose(null) }, t("new-customer")));
    }, 200);
  });
  const showWhere = () => { where.hidden = !isDelivery.checked; address.required = isDelivery.checked; };
  isDelivery.addEventListener("change", showWhere);
  isPickup.addEventListener("change", showWhere);

  openSheet(t("new-phone"), close => h("form", { onsubmit: action(async () => {
    if (fields.hidden) return choose(null);
    const contact = { contactId: chosen?.contactId ?? api.newId(), name: name.value.trim(), phone: number.value.trim() || null };
    if (!chosen || chosen.name !== contact.name || chosen.phone !== contact.phone) await api.send("SaveContact", contact);
    const draft = createDraft("phone", { customer: [contact.name, contact.phone].filter(part => part).join(", ") },
      { method: isDelivery.checked ? "Delivery" : "Pickup", contactId: contact.contactId, address: isDelivery.checked ? address.value.trim() : null });
    close();
    goTo(draft.orderId);
  }, problem) }, field(t("find-customer"), text), found, fields,
  h("div", { class: "segments" }, h("label", {}, isPickup, h("span", {}, t("pickup"))), h("label", {}, isDelivery, h("span", {}, t("delivery")))),
  where, h("button", { class: "main" }, t("continue"))));
}

// Shows it now, after each change, and every half minute because the minutes go on.
export function keepFresh(place, render) {
  keepDrafts();
  render();
  const timer = setInterval(render, 30000);
  return { update: render, close: () => clearInterval(timer) };
}
