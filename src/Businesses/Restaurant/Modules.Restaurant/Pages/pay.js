// The bill of a table: all of it at once, or each guest for their own dishes.

import * as api from "../../shared/api.js";
import { count, lineTotal, rupees, toPaisa, toThousandths } from "../../shared/amounts.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { stepper } from "../../shared/parts.js";
import { paymentPanel } from "../../shared/pay.js";
import { showReceipt } from "../../shared/receipt.js";
import { explain, t } from "../../shared/words.js";
import { data, findOrder, minutesOf, readOrders, start, titleOf } from "./data.js";

// The order that a guest's own bill was taken from, so that the next guest can pay.
const restOf = new Map();

export const payPage = {
  name: "pay",
  tabOf: ([orderId]) => findOrder(orderId)?.content.attributes?.table ? "tables" : "others",
  open(page, [orderId]) {
    let order = findOrder(orderId);
    if (!order) { location.replace(`#/${start()}`); return null; }

    // One sale for as long as this page is open. If an answer got lost, paying again finds the finished sale. For an invoice that is
    // already printed, it is the one that takes its place if the guest pays another way.
    const saleId = api.newId();
    let isLeaving = false;
    let triedChange = null;
    const problem = error => {
      isLeaving = false;

      // Somebody else already noted the money.
      if (error.code === "invoice.settled") triedChange = null;
      say(explain(error), "bad");
      readOrders().then(() => check(true)).catch(() => { /* The page looks again when the connection is back. */ });
    };
    render();

    return {
      update: type => !isLeaving && (type === null || type.startsWith("order.")) ? check(false) : null,
      close() { isLeaving = true; },
    };

    async function check(isAlways) {
      const now = findOrder(orderId);
      if (!now) {
        // It can be this very payment, whose answer got lost. Then the guest still gets the change and the receipt.
        const sales = triedChange === null ? [] : await api.ask("ListSales", { businessDate: null });
        const ours = sales.find(sale => sale.documentId === saleId || (sale.documentId === order.invoice?.saleId && sale.state === "Paid"));
        if (isLeaving) return;
        isLeaving = true;
        if (ours) return showPaid(ours.documentId);
        say(t("order-gone"), "bad");
        location.hash = `#/${start()}`;
        return;
      }
      // The answer to our own invoice got lost.
      if (now.invoice?.saleId === saleId) {
        isLeaving = true;
        return showReceipt(saleId);
      }
      const isChanged = now.version !== order.version || now.invoice?.saleId !== order.invoice?.saleId;
      if (isChanged) say(t("pay.order-changed"), "bad");
      order = now;
      if (isChanged || isAlways) render();
    }

    function nextGuest() {
      const rest = findOrder(restOf.get(orderId));
      return rest ? { title: t("pay.next-guest"), hash: `#/pay/${rest.content.orderId}` } : null;
    }

    function showPaid(documentId) {
      showReceipt(documentId, { amount: triedChange, next: nextGuest(), isKept: documentId === order.invoice?.saleId });
    }

    async function pay(payments, change, billDiscount, contactId) {
      const { invoice } = order;
      isLeaving = true;
      triedChange = change;
      const paid = invoice ? await api.send("ReceiveInvoicePayment", { saleId: invoice.saleId, payments, replacementId: saleId, contactId })
        : await api.send("CompleteSale", { sale: { saleId, orderId, lines: order.content.lines, billDiscount, payments, contactId } });
      await readOrders().catch(() => {});
      showPaid(paid.saleId);
    }

    async function printInvoice(payments, _, billDiscount) {
      isLeaving = true;
      triedChange = null;
      await api.send("IssueInvoice", { sale: { saleId, orderId, lines: order.content.lines, billDiscount, payments, contactId: null } });
      await readOrders().catch(() => {});
      showReceipt(saleId);
    }

    function cancelInvoice() {
      const reason = h("input", { required: true, maxlength: 200, autocomplete: "off" });
      openSheet(t("pay.cancel-invoice"), close => h("form", { onsubmit: action(async () => {
        isLeaving = true;
        await api.send("CancelInvoice", { saleId: order.invoice.saleId, reason: reason.value.trim() });
        await readOrders();
        close();
        location.hash = `#/order/${orderId}`;
        say(t("pay.invoice-cancelled"));
      }, error => { close(); problem(error); }) },
      h("p", {}, t("pay.cancel-invoice-hint")), field(t("cancel-why"), reason), h("button", { class: "danger" }, t("pay.cancel-invoice"))));
    }

    function render() {
      const { invoice, content: { lines, advances } } = order;
      const canTake = data.site.isStation && api.may("sales.sell");
      show(page,
        h("section", { class: "basket" },
          h("div", {}, h("div", { class: "basket-head" },
            h("button", { type: "button", class: "quiet round", "aria-label": t("back"), onclick: () => { location.hash = invoice ? `#/${payPage.tabOf([orderId])}` : `#/order/${orderId}`; } }, "←"),
            h("h1", {}, titleOf(order))),
          invoice && h("p", { class: "invoice-note warning" }, h("span", {}, t("pay.awaiting"), " · ", t("minutes", { count: minutesOf(order) })), h("bdi", {}, invoice.invoiceNumber))),
          h("ul", { class: "lines plain-lines" }, lines.map(line => h("li", {},
            h("span", { class: "line-count" }, count(line.quantity)), h("span", { class: "line-name" }, line.name),
            h("span", { class: "line-total" }, rupees(lineTotal(line)))))),
          h("div", { class: "basket-foot" },
            h("p", { class: "total" }, h("span", {}, t("total")), h("strong", {}, rupees(lines.reduce((sum, l) => sum + lineTotal(l), 0)))),
            invoice && canTake && h("div", { class: "pair invoice-actions" },
              h("button", { type: "button", onclick: () => showReceipt(invoice.saleId, { isAgain: true }) }, t("pay.print-again")),
              h("button", { type: "button", onclick: cancelInvoice }, t("pay.cancel-invoice"))),
            !invoice && advances.length === 0 && canDivide(lines) && h("button", { type: "button", onclick: () => openSplit(order) }, t("pay.by-dish")))),
        paymentPanel({ subjectId: orderId, lines, advances, invoice, canTake, problem, finish: pay, issue: invoice ? null : printInvoice,
          hasCredit: data.site.parts.includes("credit"), customerId: order.content.fulfilment.contactId }));
    }

    function openSplit(from) {
      const parts = from.content.lines.map(line => ({ line, whole: toThousandths(line.quantity), chosen: 0, newLineId: api.newId() }));
      const newOrderId = api.newId();
      const total = h("div", { class: "split-total" });
      const button = h("button", { class: "main", disabled: true }, t("pay.these"));
      const chosenLines = () => parts.filter(p => p.chosen > 0).map(p => ({ ...p.line, quantity: String(p.chosen / 1000) }));
      let asked = 0;
      const update = async () => {
        const turn = ++asked;
        const lines = chosenLines();
        button.disabled = lines.length === 0;
        if (!lines.length) return show(total, h("span", {}, t("pay.choose-dishes")));
        const price = await api.ask("PriceSale", { lines, billDiscount: "0" });
        if (turn !== asked) return;
        show(total, h("span", {}, t("pay.cash"), " ", h("strong", {}, rupees(toPaisa(price.cash.total)))),
          h("span", {}, t("pay.digital"), " ", h("strong", {}, rupees(toPaisa(price.digital.total)))));
      };
      openSheet(t("pay.by-dish"), close => h("form", { onsubmit: action(async () => {
        if (parts.every(p => p.chosen === p.whole)) return close();
        isLeaving = true;
        await api.send("SplitOrder", { orderId, basedOn: from.version, newOrderId,
          lines: parts.filter(p => p.chosen > 0).map(p => ({ lineId: p.line.lineId, quantity: String(p.chosen / 1000), newLineId: p.newLineId })) });
        await readOrders();
        restOf.set(newOrderId, orderId);
        close();
        location.hash = `#/pay/${newOrderId}`;
      }, error => { if (error.code !== "order.split-inexact") close(); problem(error); }) },
      h("p", { class: "hint" }, t("pay.by-dish-hint")),
      h("ul", { class: "split" }, parts.map(part => {
        const amount = h("output", { class: "amount" }, "0");
        const step = by => () => {
          part.chosen = Math.min(part.whole, Math.max(0, part.chosen + by));
          amount.textContent = count(part.chosen / 1000);
          update().catch(problem);
        };
        return h("li", {}, h("span", { class: "line-name" }, part.line.name, h("small", {}, t("pay.of", { count: count(part.line.quantity) }))), stepper(amount, step(-1000), step(1000)));
      })), total, button));
      update().catch(problem);
    }
  },
};

const canDivide = lines => lines.length > 1 || toThousandths(lines[0].quantity) > 1000;
