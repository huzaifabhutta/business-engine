// The bill of a table: all of it at once, or each guest for their own dishes.

import * as api from "../../shared/api.js";
import { count, lineTotal, rupees, toPaisa, toThousandths } from "../../shared/amounts.js";
import { action, h, openSheet, say, show } from "../../shared/dom.js";
import { stepper } from "../../shared/parts.js";
import { paymentPanel } from "../../shared/pay.js";
import { showReceipt } from "../../shared/receipt.js";
import { explain, t } from "../../shared/words.js";
import { data, findOrder, readOrders } from "./data.js";

// The order that a guest's own bill was taken from, so that the next guest can pay.
const restOf = new Map();

const titleOf = order => {
  const table = data.tables.find(one => one.tableId === order.content.attributes?.table);
  return table ? t("table", { name: table.name }) : order.content.attributes?.customer ?? t(order.content.channel);
};

export const payPage = {
  name: "pay",
  tabOf: ([orderId]) => findOrder(orderId)?.content.attributes?.table ? "tables" : "others",
  open(page, [orderId]) {
    let order = findOrder(orderId);
    if (!order) { location.replace("#/tables"); return null; }

    // One sale for as long as this page is open. If an answer got lost, paying again finds the finished sale.
    const saleId = api.newId();
    let isLeaving = false;
    let triedChange = null;
    const problem = error => {
      isLeaving = false;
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
        const isOurs = triedChange !== null && (await api.ask("ListSales", { businessDate: null })).some(sale => sale.documentId === saleId);
        if (isLeaving) return;
        isLeaving = true;
        if (isOurs) return showReceipt(saleId, { amount: triedChange, next: nextGuest() });
        say(t("order-gone"), "bad");
        location.hash = "#/tables";
        return;
      }
      const isChanged = now.version !== order.version;
      if (isChanged) say(t("pay.order-changed"), "bad");
      order = now;
      if (isChanged || isAlways) render();
    }

    function nextGuest() {
      const rest = findOrder(restOf.get(orderId));
      return rest ? { title: t("pay.next-guest"), hash: `#/pay/${rest.content.orderId}` } : null;
    }

    function render() {
      const { lines, advances } = order.content;
      show(page,
        h("section", { class: "ticket" },
          h("div", { class: "ticket-head" },
            h("button", { type: "button", class: "quiet round", "aria-label": t("back"), onclick: () => { location.hash = `#/order/${orderId}`; } }, "←"),
            h("h1", {}, titleOf(order))),
          h("ul", { class: "lines plain-lines" }, lines.map(line => h("li", {},
            h("span", { class: "line-count" }, count(line.quantity)), h("span", { class: "line-name" }, line.name),
            h("span", { class: "line-total" }, rupees(lineTotal(line)))))),
          h("div", { class: "ticket-foot" },
            h("p", { class: "total" }, h("span", {}, t("total")), h("strong", {}, rupees(lines.reduce((sum, l) => sum + lineTotal(l), 0)))),
            advances.length === 0 && canDivide(lines) && h("button", { type: "button", onclick: () => openSplit(order) }, t("pay.by-dish")))),
        paymentPanel({ lines, advances, canTake: data.site.isStation, problem, finish: async (payments, change) => {
          isLeaving = true;
          triedChange = change;
          await api.send("CompleteSale", { sale: { saleId, orderId, lines, billDiscount: "0", payments, contactId: null } });
          await readOrders().catch(() => {});
          showReceipt(saleId, { amount: change, next: nextGuest() });
        } }));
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
