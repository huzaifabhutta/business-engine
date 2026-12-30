// Taking money for any kind of business. What is owed in cash and digitally is known before anyone chooses, because the tax can
// depend on it. The engine works out both totals. This page only divides them.

import * as api from "./api.js";
import { fromPaisa, rupees, shareEqually, toPaisa } from "./amounts.js";
import { action, field, h, show } from "./dom.js";
import { keypad } from "./keypad.js";
import { stepper } from "./parts.js";
import { t } from "./words.js";

const digital = ["Card", "Raast", "Wallet"];
const isDigital = method => method !== "Cash" && method !== "CustomerCredit";

// "finish" gets the payments and the change to give back.
export function paymentPanel({ lines, advances = [], canTake, finish, problem }) {
  const totals = h("div", { class: "pay-totals" });
  const panel = h("div", { class: "pay-panel" });
  let price = null;
  let chosen = null;

  api.ask("PriceSale", { lines, billDiscount: "0" }).then(answer => { price = answer; render(); }).catch(problem);
  return h("section", { class: "pay" }, totals, panel);

  function totalFor(methods) {
    return [...advances.map(a => a.method), ...methods].every(isDigital) ? price.digital : price.cash;
  }

  // What is still to be paid after the advance payments.
  function dueFor(methods) {
    return toPaisa(totalFor(methods).total) - advances.reduce((sum, a) => sum + toPaisa(a.amount), 0);
  }

  function render() {
    const choice = (kind, method) => h("button", { type: "button", "aria-pressed": chosen === kind ? "true" : "false", onclick: () => choose(kind) },
      h("span", {}, t(`pay.${kind}`)), h("strong", {}, rupees(dueFor([method]))),
      h("small", {}, t("pay.tax", { amount: rupees(toPaisa(totalFor([method]).tax)) })));
    totals.parentElement.classList.toggle("chosen", chosen !== null);
    show(totals, choice("cash", "Cash"), choice("digital", "Card"));
    if (!canTake) return show(panel, h("p", { class: "hint" }, t("pay.not-here")));
    if (!chosen) return show(panel, h("button", { type: "button", onclick: () => choose("shares") }, t("pay.shares")));
    show(panel, { cash, digital: digitally, shares }[chosen]());
    panel.querySelector("input:not([type=radio])")?.focus({ preventScroll: true });
  }

  function choose(kind) {
    if (!canTake) return;
    chosen = kind;
    render();
  }

  function pay(parts, change = 0) {
    const payments = parts.map(p => ({ method: p.method, amount: fromPaisa(p.amount), reference: p.reference || null }));
    return finish([...advances, ...payments], change);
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
      h("div", { class: "pay-foot" }, h("p", { class: "total" }, h("span", {}, t("pay.change")), change), button));
  }

  function digitally() {
    const due = dueFor(["Card"]);
    const kinds = digital.map((method, i) => ({ method, input: h("input", { type: "radio", name: "method", checked: i === 0 }) }));
    const reference = h("input", { maxlength: 60, autocomplete: "off", dir: "ltr" });
    return h("form", { onsubmit: action(() => pay([{ method: kinds.find(k => k.input.checked).method, amount: due, reference: reference.value.trim() }]), problem) },
      h("div", { class: "segments" }, kinds.map(({ method, input }) => h("label", {}, input, h("span", {}, t(`method.${method}`))))),
      field(t("pay.reference"), reference, t("pay.reference-hint")),
      h("button", { class: "main" }, t("pay.take", { amount: rupees(due) })));
  }

  // One bill with several payments. Amounts that nobody typed share what is left, so they always add up.
  function shares() {
    let parts = [{ method: "Cash", typed: null }, { method: "Cash", typed: null }];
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
      button.disabled = parts.reduce((sum, p) => sum + p.amount, 0) !== due || parts.some(p => !(p.amount > 0));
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
      h("p", { class: "hint" }, t("pay.mixed-hint")), button);
  }
}

// The exact amount, and what people are likely to hand over.
function likelyNotes(due) {
  const up = note => Math.ceil(due / note) * note;
  return [...new Set([due, up(10000), up(50000), up(100000), up(500000)])].slice(0, 5);
}
