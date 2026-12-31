// The cash of the day. The expected amount never reaches this page before the counted one was sent, so nobody can count towards it.

import * as api from "./api.js";
import { fromPaisa, rupees, toPaisa } from "./amounts.js";
import { goTo } from "./applications.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { nameOf } from "./names.js";
import { ownPrinter } from "./printers.js";
import { dateAndTime, dayText } from "./parts.js";
import { explain, t } from "./words.js";

const notes = [5000, 1000, 500, 100, 50, 20, 10, 5, 2, 1];
const problem = error => say(explain(error), "bad");

// What was counted already, so that a look at another page does not lose it.
const counted = new Map();

// "payAt" says on which page an order is paid.
export function cashPage(site, { payAt = null } = {}) {
  return {
    name: "cash",
    title: "cash",
    open(page) {
      let day = null;
      let result = null;
      let hasDrawer = false;
      const read = async () => {
        [day, hasDrawer] = await Promise.all([api.ask("ReadOpenDay"), ownPrinter().then(p => p?.hasDrawer === true, () => false)]);
        if (!result) render();
      };
      read().catch(problem);
      return { update: type => type === null || /^(sale|cash|order|day)\./.test(type) ? read() : null };

      function holders() {
        return day.holders.length ? day.holders : [{ holderId: api.device().deviceId, name: t("cash.this-drawer"), hasOpeningFloat: false }];
      }

      function render() {
        const own = day.holders.find(holder => holder.holderId === api.device().deviceId);
        const keyOf = holder => `${day.businessDate} ${holder.holderId}`;
        const isAllCounted = holders().every(holder => counted.has(keyOf(holder)));
        show(page,
          h("section", {}, h("h1", {}, t("cash.day", { date: dayText(day.businessDate) })),
            h("div", { class: "actions" },
              !own?.hasOpeningFloat && h("button", { type: "button", class: "main", onclick: () => move("OpeningFloat") }, t("cash.OpeningFloat")),
              h("button", { type: "button", onclick: () => move("PaidIn") }, t("cash.PaidIn")),
              h("button", { type: "button", onclick: () => move("PaidOut") }, t("cash.PaidOut")),
              hasDrawer && h("button", { type: "button", onclick: openDrawer }, t("cash.open-drawer")))),
          held(),
          dueInvoices(day, payAt),
          moves(),
          h("section", {}, h("h1", {}, t("cash.close")),
            h("p", { class: "hint" }, t("cash.close-hint")),
            day.openOrders > 0 && h("p", { class: "warning" }, t("cash.open-orders", { count: day.openOrders })),
            h("div", { class: "rows" }, holders().map(holder => h("div", { class: "row" },
              h("div", {}, h("strong", {}, holder.name),
                h("small", {}, counted.has(keyOf(holder)) ? t("cash.counted", { amount: rupees(counted.get(keyOf(holder))) }) : t("cash.not-counted"))),
              h("button", { type: "button", onclick: () => countCash(holder, keyOf(holder)) }, t("cash.count"))))),
            h("div", { class: "actions" }, h("button", { type: "button", class: "main", disabled: !isAllCounted, onclick: () => confirmClose(keyOf) }, t("cash.close")))));
      }

      function held() {
        if (day.held.length === 0) return null;
        return h("section", {}, h("h1", {}, t("cash.held")), h("p", { class: "hint" }, t("cash.held-hint")),
          h("div", { class: "rows" }, day.held.map(person => h("div", { class: "row", "data-holder": person.userId },
            h("div", {}, h("strong", {}, person.name), h("small", {}, person.offeredAt ? t("cash.offered", { time: dateAndTime(person.offeredAt) }) : t("cash.not-offered"))),
            h("strong", {}, rupees(toPaisa(person.amount))),
            toPaisa(person.amount) > 0 && h("button", { type: "button", class: person.offeredAt ? "main" : null, onclick: () => receive(person) }, t("cash.receive"))))));
      }

      // Unlike a drawer, the person knows the amount already. So the counter sees it too, and enters what is really there.
      function receive(person) {
        const amount = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr" });
        openSheet(t("cash.receive-from", { name: person.name }), close => h("form", { onsubmit: action(async () => {
          const paisa = readAmount(amount);
          if (!paisa) return say(t("cash.amount-wrong"), "bad");
          try {
            const rest = toPaisa(await api.send("ReceiveCash", { userId: person.userId, held: person.amount, received: fromPaisa(paisa) }));
            say(rest === 0 ? t("cash.received-all", { amount: rupees(paisa), name: person.name }) : t("cash.received-part", { amount: rupees(paisa), rest: rupees(rest), name: person.name }));
            close();
          } catch (error) {
            if (error.code === "cash.held-changed") close();
            throw error;
          } finally {
            await read();
          }
        }, problem) }, h("p", { class: "hint" }, t("cash.receive-hint")),
        h("p", { class: "result-amount" }, `${t("cash.held-amount")}: `, h("bdi", {}, rupees(toPaisa(person.amount)))),
        field(t("cash.received-amount"), amount), h("button", { class: "main" }, t("cash.receive"))));
      }

      function moves() {
        if (day.moves.length === 0) return null;
        return h("section", {}, h("h1", {}, t("cash.moves")), h("div", { class: "rows" }, day.moves.map(one => h("div", { class: "row bill" },
          h("div", {}, h("strong", {}, t(one.isAccountPayment ? "cash.AccountPayment" : `cash.${one.kind}`), one.reason && h("bdi", {}, `: ${one.reason}`)),
            h("small", {}, h("bdi", {}, dateAndTime(one.movedAt)), " · ", nameOf(one.operatorId) ?? "–")),
          h("strong", {}, rupees(toPaisa(one.amount), one.kind === "PaidOut" ? "\u2212" : ""))))));
      }

      function move(kind) {
        const amount = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr" });
        const reason = h("input", { required: true, maxlength: 200, autocomplete: "off" });
        openSheet(t(`cash.${kind}`), close => h("form", { onsubmit: action(async () => {
          const paisa = readAmount(amount);
          if (!paisa) return say(t("cash.amount-wrong"), "bad");
          await api.send("MoveCash", { holderId: api.device().deviceId, kind, amount: fromPaisa(paisa), reason: kind === "OpeningFloat" ? null : reason.value.trim() });
          close();
          say(t("saved"));
          await read();
        }, problem) }, h("p", { class: "hint" }, t(`cash.${kind}-hint`)), field(t("cash.amount"), amount),
        kind !== "OpeningFloat" && field(t("devices.reason"), reason), h("button", { class: "main" }, t("save"))));
      }

      function openDrawer() {
        const reason = h("input", { required: true, maxlength: 200, autocomplete: "off" });
        openSheet(t("cash.open-drawer"), close => h("form", { onsubmit: action(async () => {
          await api.send("OpenDrawer", { reason: reason.value.trim() });
          close();
        }, problem) }, h("p", { class: "hint" }, t("cash.open-drawer-hint")), field(t("devices.reason"), reason), h("button", { class: "main" }, t("cash.open-drawer"))));
      }

      function countCash(holder, key) {
        const total = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr", value: counted.has(key) ? fromPaisa(counted.get(key)) : "" });
        const inputs = notes.map(note => ({ note, input: h("input", { inputmode: "numeric", autocomplete: "off", dir: "ltr", "aria-label": rupees(note * 100), oninput: () => {
          const pieces = inputs.map(i => /^\d{0,5}$/.test(i.input.value.trim()) ? Number(i.input.value.trim()) : NaN);
          const sum = pieces.reduce((all, piece, i) => all + piece * notes[i], 0);
          total.value = Number.isNaN(sum) ? "" : String(sum);
        } }) }));
        openSheet(`${t("cash.count")}: ${holder.name}`, close => h("form", { onsubmit: action(async () => {
          const paisa = readAmount(total);
          if (paisa === null) return say(t("cash.amount-wrong"), "bad");
          counted.set(key, paisa);
          close();
          render();
        }, problem) }, h("p", { class: "hint" }, t("cash.count-hint")),
        h("div", { class: "count-notes" }, inputs.map(({ note, input }) => h("label", {}, h("span", {}, rupees(note * 100), " ×"), input))),
        field(t("cash.counted-total"), total), h("button", { class: "main" }, t("cash.count-done"))));
      }

      function confirmClose(keyOf) {
        openSheet(t("cash.close"), close => h("form", { onsubmit: action(async () => {
          const counts = holders().map(holder => ({ holderId: holder.holderId, counted: fromPaisa(counted.get(keyOf(holder))) }));
          const names = new Map(holders().map(holder => [holder.holderId, holder.name]));
          result = await api.send("CloseDay", { businessDate: day.businessDate, counts });
          counted.clear();
          close();
          renderResult(names);
        }, problem) }, h("p", {}, t("cash.close-sure", { date: dayText(day.businessDate) })),
        day.held.length > 0 && h("p", { class: "warning" }, t("cash.still-held", { names: day.held.map(person => `${person.name} ${rupees(toPaisa(person.amount))}`).join(", ") })), h("button", { class: "main" }, t("cash.close"))));
      }

      function renderResult(names) {
        show(page, h("section", {}, h("h1", {}, t("cash.closed", { date: dayText(result.businessDate) })),
          h("div", { class: "cards" }, result.holders.map(holder => {
            const difference = toPaisa(holder.difference);
            return h("div", { class: `card result ${difference === 0 ? "exact" : "off-by"}` }, h("span", {}, names.get(holder.holderId)),
              h("strong", { class: "result-amount" }, difference === 0 ? t("cash.exact") : t(difference < 0 ? "cash.missing" : "cash.too-much", { amount: rupees(Math.abs(difference)) })),
              h("small", {}, t("cash.expected", { amount: rupees(toPaisa(holder.expected)) })),
              h("small", {}, t("cash.counted", { amount: rupees(toPaisa(holder.counted)) })));
          }))),
          dueInvoices(result, null),
          h("section", {},
          h("div", { class: "actions" },
            api.may("reports.view") && h("button", { type: "button", class: "main", onclick: () => goTo("reports", "SalesSummary", result.businessDate, result.businessDate) }, t("cash.to-reports")),
            h("button", { type: "button", onclick: () => { result = null; read().catch(problem); } }, t("cash.next-day")))));
      }
    },
  };
}

// Nobody has paid them, so no drawer counts them.
function dueInvoices({ dueInvoices: invoices = [] }, payAt) {
  if (invoices.length === 0) return null;
  return h("section", {}, h("h1", {}, t("cash.due")), h("p", { class: "hint" }, t("cash.due-hint")),
    h("div", { class: "rows" }, invoices.map(invoice => {
      const isOpen = payAt && invoice.orderId;
      return h(isOpen ? "button" : "div", { type: isOpen ? "button" : null, class: "row bill", onclick: isOpen ? () => { location.hash = payAt(invoice.orderId); } : null },
        h("div", {}, h("strong", {}, invoice.notes.length ? invoice.notes.map(note => `${t(`receipt.${note.label}`)} ${note.value}`).join(", ") : h("bdi", {}, invoice.invoiceNumber)),
          h("small", {}, h("bdi", {}, invoice.invoiceNumber), " · ", h("bdi", {}, dateAndTime(invoice.issuedAt)), " · ", nameOf(invoice.operatorId) ?? "–")),
        h("strong", {}, rupees(toPaisa(invoice.amount))));
    })));
}

const readAmount = input => toPaisa(input.value.replace(/,/g, ""));
