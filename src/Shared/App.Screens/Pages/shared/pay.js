// Taking money for any kind of business. What is owed in cash and digitally is known before anyone chooses, because the tax can
// depend on it. The engine works out both totals. This page only divides them.

import { accountPanel } from "./account.js";
import * as api from "./api.js";
import { fromPaisa, lineTotal, rupees, shareEqually, toPaisa } from "./amounts.js";
import { action, field, h, say, show } from "./dom.js";
import { amountOf, nameOf, openDiscount } from "./discount.js";
import { keypad } from "./keypad.js";
import { stepper } from "./parts.js";
import { t } from "./words.js";

const digital = ["Card", "Raast", "Wallet"];
const isDigital = method => method !== "Cash" && method !== "CustomerCredit";

// By order or sale, so that nobody types it again after a look at another page.
const discounts = new Map();

// "subjectId" is the order, or the sale if there is no order. "finish" gets the payments, the change to give back and the discount.
// "issue" gets the same without the change, to print the invoice before the money is there. "invoice" is one that was printed so.
// "hasCredit" says whether a customer can also pay later, and "customerId" who it is, if that is known.
export function paymentPanel({ subjectId, lines, advances = [], canTake, finish, problem, issue = null, invoice = null, hasCredit = false, customerId = null }) {
  const totals = h("div", { class: "pay-totals" });
  const offer = h("div", { class: "pay-discount" });
  const panel = h("div", { class: "pay-panel" });
  const subtotal = lines.reduce((sum, l) => sum + lineTotal(l), 0);
  const paid = advances.reduce((sum, a) => sum + toPaisa(a.amount), 0);
  let price = null;
  let chosen = null;

  // What the customer said when the invoice was printed. Most of them pay that way.
  const planned = invoice?.payments.slice(advances.length) ?? [];

  load().catch(problem);
  return h("section", { class: "pay" }, totals, offer, panel);

  function ask(amount) {
    return invoice ? api.ask("PriceInvoice", { saleId: invoice.saleId }) : api.ask("PriceSale", { lines, subjectId, billDiscount: fromPaisa(amount) });
  }

  async function load() {
    const amount = discountNow();
    let answer = amount === null ? null : await ask(amount);
    if (answer === null || (amount > 0 && !isPossible(answer)) || (amount > 0 && answer.approvalNeeded)) {
      // The order is not the one that the discount was for.
      discounts.delete(subjectId);
      say(t("discount.again"), "bad");
      answer = await ask(0);
    }
    price = answer;
    if (canTake && !chosen && planned.length) chosen = planned.length > 1 ? "shares" : isDigital(planned[0].method) ? "digital" : "cash";
    render();
  }

  // The discount in paisa. Nothing if it is larger than the bill.
  function discountNow() {
    const discount = invoice ? null : discounts.get(subjectId);
    return discount ? amountOf(discount, subtotal) : 0;
  }

  // What was paid before cannot be more than the bill.
  function isPossible(answer) {
    return [answer.cash, answer.digital].every(total => toPaisa(total.total) >= paid);
  }

  function renderDiscount() {
    const discount = discounts.get(subjectId);
    const use = chosenOne => { if (chosenOne) discounts.set(subjectId, chosenOne); else discounts.delete(subjectId); return load(); };
    show(offer, !canTake || invoice ? null : discount
      ? [h("span", {}, nameOf(discount)), h("strong", {}, rupees(discountNow(), "−")), h("button", { type: "button", onclick: action(() => use(null), problem) }, t("discount.remove"))]
      : h("button", { type: "button", onclick: () => openDiscount({ subjectId, subtotal, ask, isPossible, use, problem }) }, t("discount")));
  }

  function totalFor(methods) {
    return [...advances.map(a => a.method), ...methods].every(isDigital) ? price.digital : price.cash;
  }

  // What is still to be paid after the advance payments.
  function dueFor(methods) {
    return toPaisa(totalFor(methods).total) - paid;
  }

  function render() {
    const choice = (kind, method) => h("button", { type: "button", "aria-pressed": chosen === kind ? "true" : "false", onclick: () => choose(kind) },
      h("span", {}, t(`pay.${kind}`)), h("strong", {}, rupees(dueFor([method]))),
      h("small", {}, t("pay.tax", { amount: rupees(toPaisa(totalFor([method]).tax)) })));
    totals.parentElement.classList.toggle("chosen", chosen !== null);
    show(totals, choice("cash", "Cash"), choice("digital", "Card"));
    renderDiscount();
    if (!canTake) return show(panel, h("p", { class: "hint" }, t("pay.not-here")));
    if (!chosen) return show(panel, h("div", { class: "pay-buttons" },
      h("button", { type: "button", onclick: () => choose("shares") }, t("pay.shares")),
      hasCredit && h("button", { type: "button", onclick: () => choose("account") }, t("pay.account"))));
    show(panel, { cash, digital: digitally, shares, account }[chosen]());
    panel.querySelector("input:not([type=radio])")?.focus({ preventScroll: true });
  }

  function choose(kind) {
    if (!canTake) return;
    chosen = kind;
    render();
  }

  function pay(parts, change = 0, use = finish, contactId = null) {
    // Nothing is paid for what is free.
    const payments = parts.filter(p => p.amount > 0).map(p => ({ method: p.method, amount: fromPaisa(p.amount), reference: p.reference || null }));
    return use([...advances, ...payments], change, fromPaisa(discountNow()), contactId);
  }

  // The invoice can be on the table before the money is there. Nobody needs one if everything was paid before.
  function printInvoice(payments, due) {
    return issue && due > 0 && h("button", { type: "button", onclick: action(() => pay(payments(), 0, issue), problem) }, t("pay.print-invoice"));
  }

  // The tax can be another one than on the printed invoice.
  function newInvoice(methods) {
    const isOther = invoice && toPaisa(totalFor(methods).total) !== toPaisa(invoice.total);
    return isOther ? h("p", { class: "warning" }, t("pay.invoice-replaced")) : null;
  }

  function cash() {
    const due = dueFor(["Cash"]);
    const received = h("input", { inputmode: "none", autocomplete: "off", dir: "ltr", oninput: () => update() });
    const change = h("strong", {});
    const button = h("button", { class: "main" }, t("pay.take", { amount: rupees(due) }));
    const given = () => received.value.trim() ? toPaisa(received.value.replace(/,/g, "")) : due;
    const update = () => {
      const more = given() === null ? null : given() - due;
      change.textContent = more === null || more < 0 ? "–" : rupees(more);
      button.disabled = more === null || more < 0;
    };
    update();

    // Selected, so that the next key begins another amount.
    const use = amount => {
      received.value = fromPaisa(amount).replace(/\.00$/, "");
      received.focus({ preventScroll: true });
      received.select();
      update();
    };
    return h("form", { class: "cash", onsubmit: action(() => pay([{ method: "Cash", amount: due }], given() - due), problem) },
      h("div", { class: "cash-given" }, field(t("pay.received"), received, t("pay.received-hint")),
        h("div", { class: "notes" }, likelyNotes(due).map(amount => h("button", { type: "button", onclick: () => use(amount) }, rupees(amount))))),
      keypad(received, 9, "00"),
      h("div", { class: "pay-foot" }, newInvoice(["Cash"]), h("p", { class: "total" }, h("span", {}, t("pay.change")), change),
        h("div", { class: "pay-buttons" }, printInvoice(() => [{ method: "Cash", amount: due }], due), button)));
  }

  function digitally() {
    const due = dueFor(["Card"]);
    const first = planned.length === 1 && isDigital(planned[0].method) ? planned[0].method : digital[0];
    const kinds = digital.map(method => ({ method, input: h("input", { type: "radio", name: "method", checked: method === first }) }));
    const reference = h("input", { maxlength: 60, autocomplete: "off", dir: "ltr" });
    const payments = () => [{ method: kinds.find(k => k.input.checked).method, amount: due, reference: reference.value.trim() }];
    return h("form", { onsubmit: action(() => pay(payments()), problem) },
      h("div", { class: "segments" }, kinds.map(({ method, input }) => h("label", {}, input, h("span", {}, t(`method.${method}`))))),
      field(t("pay.reference"), reference, t("pay.reference-hint")), newInvoice(["Card"]),
      h("div", { class: "pay-buttons" }, printInvoice(payments, due), h("button", { class: "main" }, t("pay.take", { amount: rupees(due) }))));
  }

  // Somebody known pays later, all of it or what is left after some cash.
  function account() {
    const due = dueFor(["CustomerCredit"]);
    return accountPanel({ due, customerId, problem, before: () => newInvoice(["CustomerCredit"]),
      charge: (contactId, cash) => pay([{ method: "Cash", amount: cash }, { method: "CustomerCredit", amount: due - cash }], 0, finish, contactId) });
  }

  // One bill with several payments. Amounts that nobody typed share what is left, so they always add up.
  function shares() {
    let parts = planned.length > 1 ? planned.map(p => ({ method: p.method, typed: p.amount })) : [{ method: "Cash", typed: null }, { method: "Cash", typed: null }];
    const other = h("div", {});
    const print = printInvoice(() => parts, dueFor(["Card"]));
    const rows = h("div", { class: "shares" });
    const number = h("output", { class: "amount" });
    const total = h("strong", {});
    const button = h("button", { class: "main" }, t("pay.finish"));
    const step = by => () => {
      const count = Math.min(20, Math.max(2, parts.length + by));
      parts = Array.from({ length: count }, (_, i) => parts[i] ?? { method: "Cash", typed: null });
      build();
    };
    const update = () => {
      const due = dueFor(parts.map(p => p.method));
      const open = parts.filter(p => p.typed === null);
      const left = due - parts.reduce((sum, p) => sum + (p.typed === null ? 0 : toPaisa(p.typed) ?? NaN), 0);
      const equal = left > 0 ? shareEqually(left, open.length) : open.map(() => 0);
      open.forEach((p, i) => { p.amount = equal[i]; p.input.value = fromPaisa(equal[i]); });
      for (const p of parts) if (p.typed !== null) p.amount = toPaisa(p.typed);
      total.textContent = rupees(due);
      show(other, newInvoice(parts.map(p => p.method)));
      button.disabled = parts.reduce((sum, p) => sum + p.amount, 0) !== due || parts.some(p => !(p.amount > 0));
      if (print) print.disabled = button.disabled;
    };
    const build = () => {
      number.textContent = parts.length;
      show(rows, parts.map((p, i) => {
        p.input = h("input", { inputmode: "decimal", autocomplete: "off", dir: "ltr", "aria-label": t("pay.share", { number: i + 1 }),
          oninput: () => { p.typed = p.input.value.trim() ? p.input.value.replace(/,/g, "").trim() : null; update(); } });
        if (p.typed !== null) p.input.value = p.typed;
        return h("div", { class: "share" }, h("span", {}, i + 1), p.input,
          h("select", { "aria-label": t("pay.share-method", { number: i + 1 }), onchange: event => { p.method = event.target.value; update(); } },
            ["Cash", ...digital].map(m => h("option", { value: m, selected: m === p.method }, t(`method.${m}`)))));
      }));
      update();
    };
    build();
    return h("form", { onsubmit: action(() => pay(parts), problem) },
      h("div", { class: "total" }, h("span", {}, t("pay.how-many")), stepper(number, step(-1), step(1))), rows,
      h("p", { class: "total" }, h("span", {}, t("pay.total")), total),
      h("p", { class: "hint" }, t("pay.mixed-hint")), other, h("div", { class: "pay-buttons" }, print, button));
  }
}

// The exact amount, and what people are likely to hand over.
function likelyNotes(due) {
  const up = note => Math.ceil(due / note) * note;
  return [...new Set([due, up(10000), up(50000), up(100000), up(500000)])].slice(0, 5);
}
