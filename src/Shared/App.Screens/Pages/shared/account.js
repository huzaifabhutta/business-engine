// Finds the customer who pays later, and shows how much more they may owe.

import * as api from "./api.js";
import { rupees, toPaisa } from "./amounts.js";
import { action, field, h, show } from "./dom.js";
import { t } from "./words.js";

const Shortest = 3;

// "charge" gets the customer and what they pay in cash now.
export function accountPanel({ due, customerId, problem, before, charge }) {
  const place = h("div", { class: "pay-account" });
  if (customerId) choose(customerId).catch(problem);
  else search();
  return place;

  function search() {
    const text = h("input", { type: "search", autocomplete: "off", dir: "auto", placeholder: t("customers.find"), "aria-label": t("customers.find"), oninput: () => {
      clearTimeout(timer);
      timer = setTimeout(() => find().catch(problem), 200);
    } });
    const found = h("div", { class: "rows" });
    let timer = null;
    show(place, text, found, h("p", { class: "hint" }, t("customers.find-hint")));

    async function find() {
      const typed = text.value;
      const contacts = typed.trim().length < Shortest ? null : await api.ask("FindContacts", { text: typed });
      if (typed !== text.value) return;
      show(found, contacts?.length === 0 && h("p", { class: "empty" }, t("customers.not-found")), contacts?.map(c =>
        h("button", { type: "button", class: "row", onclick: action(() => choose(c.contactId), problem) }, h("strong", {}, h("bdi", {}, c.name)), c.phone && h("bdi", { dir: "ltr" }, c.phone))));
    }
  }

  async function choose(contactId) {
    const { customer } = await api.ask("ReadCustomer", { contactId, after: null });
    const hasLimit = customer.creditLimit !== null;
    const left = hasLimit ? toPaisa(customer.creditLimit) - toPaisa(customer.balance) : 0;
    const cash = h("input", { inputmode: "decimal", autocomplete: "off", dir: "ltr", maxlength: 15, oninput: () => update() });
    const button = h("button", { class: "main" });
    const warning = h("div", {});
    const paidNow = () => cash.value.trim() ? toPaisa(cash.value.replace(/,/g, "")) : 0;
    const update = () => {
      const now = paidNow();
      const later = now === null || now < 0 || now >= due ? null : due - now;
      button.textContent = later === null ? t("pay.account") : t("pay.account-charge", { amount: rupees(later) });
      button.disabled = !hasLimit || later === null || later > left;
      show(warning, !hasLimit ? h("p", { class: "warning" }, t("customers.no-credit")) : later !== null && later > left && h("p", { class: "warning" }, t("customers.over-limit")));
    };
    update();
    show(place, h("form", { onsubmit: action(() => charge(contactId, paidNow()), problem) },
      h("div", { class: "row account-customer" }, h("div", {}, h("strong", {}, h("bdi", {}, customer.name)), customer.phone && h("small", {}, h("bdi", { dir: "ltr" }, customer.phone))),
        h("button", { type: "button", onclick: search }, t("customers.change"))),
      h("dl", { class: "figures" },
        h("div", {}, h("dt", {}, t("customers.balance")), h("dd", {}, rupees(toPaisa(customer.balance)))),
        h("div", {}, h("dt", {}, t("customers.available")), h("dd", {}, hasLimit ? rupees(Math.max(0, left)) : "–"))),
      field(t("pay.account-cash"), cash, t("pay.account-cash-hint")), before(), warning,
      h("div", { class: "pay-buttons" }, button)));
    cash.focus({ preventScroll: true });
  }
}
