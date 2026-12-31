// Finding a bill again, to print it once more or to pay something back.

import * as api from "./api.js";
import { count, rupees, toPaisa, toThousandths } from "./amounts.js";
import { askForApproval, needsApproval } from "./approval.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { nameOf } from "./names.js";
import { dateAndTime, stepper } from "./parts.js";
import { showReceipt } from "./receipt.js";
import { explain, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const isReturn = bill => bill.kind === "CreditNote";

// Nobody pays back what was never paid. An invoice of this kind is cancelled at its order.
const isPaid = bill => !bill.state || bill.state === "Paid";
const placeOf = bill => bill.notes.map(note => `${t(`receipt.${note.label}`)} ${note.value}`).join(", ");
const amountOf = bill => rupees((isReturn(bill) ? -1 : 1) * toPaisa(bill.total));

export function billsPage(site, { hasReceipts = true, findDay = null } = {}) {
  const methodsOf = bill => [...new Set(bill.payments.map(p => t(`method.${p.method}`)))].join(", ");

  return {
    name: "bills",
    title: "bills",
    open(page) {
      let bills = [];
      const date = h("input", { type: "date", "aria-label": t("bills.day"), onchange: () => read().catch(problem) });
      const search = h("input", { type: "search", placeholder: t("bills.find"), "aria-label": t("bills.find"), autocomplete: "off", dir: "auto", oninput: () => render() });
      const list = h("div", { class: "rows" });
      show(page, h("section", {}, h("div", { class: "filters" }, search, api.may("receipts.old") && date), list));
      start().catch(problem);
      return { update: type => type === null || /^(sale|receipt|order)\./.test(type) ? read() : null };

      // At the counter, no day means the one that is open. An owner wants the last one with a sale.
      async function start() {
        if (findDay) date.value = await findDay();
        await read();
      }

      async function read() {
        const day = date.value || null;
        const answer = await api.ask("ListSales", { businessDate: day });
        if (day !== (date.value || null)) return;
        bills = answer;
        render();
      }

      function render() {
        const text = search.value.trim().toLowerCase();
        const found = bills.filter(b => [b.invoiceNumber, placeOf(b), nameOf(b.operatorId) ?? "", ...b.lines.map(l => l.name)].some(part => part.toLowerCase().includes(text)));
        show(list, found.length === 0 && h("p", { class: "empty" }, t(bills.length ? "bills.not-found" : "bills.none")),
          found.map(bill => h("button", { type: "button", class: "row bill", onclick: () => openBill(bill) },
            h("div", {}, h("strong", { dir: "ltr" }, bill.invoiceNumber), signOf(bill) && [" ", h("span", { class: "badge" }, signOf(bill))],
              h("small", {}, bill.notes.length > 0 && [placeOf(bill), " · "], h("bdi", {}, dateAndTime(bill.completedAt)), " · ", nameOf(bill.operatorId) ?? "–", bill.payments.length > 0 && [" · ", methodsOf(bill)])),
            h("strong", {}, amountOf(bill)))));
      }

      // The credit note of an invoice that nobody paid gave nothing back.
      function signOf(bill) {
        const state = isReturn(bill) ? bills.find(b => b.documentId === bill.originalDocumentId)?.state : bill.state;
        return state === "Cancelled" ? t("bills.cancelled") : state === "Due" ? t("pay.awaiting") : isReturn(bill) ? t("bills.return") : null;
      }

      function openBill(bill) {
        const canReturn = !isReturn(bill) && isPaid(bill) && site.isStation && bill.lines.some(l => left(l) > 0);
        openSheet(h("bdi", {}, bill.invoiceNumber), close => [
          h("ul", { class: "plain bill-lines" }, bill.lines.map(line => h("li", {},
            h("span", {}, `${count(line.quantity)} × ${line.name}`, toThousandths(line.returned) > 0 && h("small", {}, t("bills.returned", { count: count(line.returned) }))),
            h("span", {}, rupees(toPaisa(line.total)))))),
          h("p", { class: "total" }, h("span", {}, t("pay.total")), h("strong", {}, amountOf(bill))),
          h("div", { class: "sheet-foot" },
            canReturn && h("button", { type: "button", class: "danger", onclick: () => { close(); openReturn(bill); } }, t("bills.take-back")),
            hasReceipts && h("button", { type: "button", class: "main", onclick: () => { close(); showReceipt(bill.documentId, { home: "bills", isAgain: true }); } }, t("bills.receipt-again"))),
        ]);
      }

      function openReturn(bill) {
        const returnId = api.newId();
        const parts = bill.lines.filter(l => left(l) > 0).map(line => ({ line, chosen: 0 }));
        const total = h("strong", {}, "–");
        const reason = h("input", { required: true, maxlength: 200, autocomplete: "off" });
        const method = h("select", {}, ["Cash", "Card", "Raast", "Wallet", ...(bill.payments.some(p => p.method === "CustomerCredit") ? ["CustomerCredit"] : [])].map(m =>
          h("option", { value: m, selected: m === bill.payments[0].method }, t(`method.${m}`))));
        const button = h("button", { class: "danger", disabled: true }, t("bills.pay-back"));
        const lines = () => parts.filter(p => p.chosen > 0).map(p => ({ saleLineId: p.line.lineId, quantity: String(p.chosen / 1000), isBackInStock: false }));
        let price = null;
        let asked = 0;
        const update = async () => {
          const turn = ++asked;
          button.disabled = true;
          if (lines().length === 0) { total.textContent = "–"; return; }
          const answer = await api.ask("PriceReturn", { saleId: bill.documentId, lines: lines() });
          if (turn !== asked) return;
          price = answer;
          total.textContent = rupees(toPaisa(price.total));
          button.disabled = false;
        };

        openSheet(t("bills.take-back"), close => h("form", { onsubmit: action(async () => {
          const chosen = { returnId, saleId: bill.documentId, lines: lines(), refunds: [{ method: method.value, amount: price.total, reference: null }] };
          const isCash = method.value === "Cash";
          const run = async (send, why) => {
            await send("ReturnGoods", { return: { ...chosen, reason: why } });
            showReceipt(returnId, { home: "bills", amount: isCash ? toPaisa(price.total) : 0, amountTitle: "bills.give" });
          };
          try { await run(api.send, reason.value.trim()); } catch (error) {
            if (!needsApproval(error)) throw error;
            askForApproval({
              staff: site.staff, needs: "sales.return", work: run, onProblem: problem, givenReason: reason.value.trim(),
              words: { title: "bills.take-back", explain: "bills.approval", why: "bills.why", go: "bills.pay-back" },
            });
          }
          close();
        }, problem) },
        h("ul", { class: "split" }, parts.map(part => {
          const amount = h("output", { class: "amount" }, "0");
          const step = by => () => {
            part.chosen = Math.min(left(part.line), Math.max(0, part.chosen + by));
            amount.textContent = count(part.chosen / 1000);
            update().catch(problem);
          };
          return h("li", {}, h("span", { class: "line-name" }, part.line.name, h("small", {}, t("bills.of", { count: count(left(part.line) / 1000) }))), stepper(amount, step(-1000), step(1000)));
        })),
        field(t("bills.why"), reason), field(t("bills.how"), method),
        h("p", { class: "total" }, h("span", {}, t("bills.amount")), total), button));
      }
    },
  };
}

const left = line => toThousandths(line.quantity) - toThousandths(line.returned);
