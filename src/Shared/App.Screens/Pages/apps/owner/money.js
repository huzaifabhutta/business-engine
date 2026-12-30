// Card, Raast and wallet money: what arrived, what is still missing, and what nobody can place without a person.

import * as api from "../../shared/api.js";
import { fromPaisa, rupees, toPaisa } from "../../shared/amounts.js";
import { action, field, h, openSheet, say, show } from "../../shared/dom.js";
import { dayText } from "../../shared/parts.js";
import { explain, t } from "../../shared/words.js";
import { openImport } from "./statement.js";

const problem = error => say(explain(error), "bad");
const methods = ["Card", "Raast", "Wallet"];
const money = amount => rupees(toPaisa(amount));

// The first one that has something is what an owner should look at first.
const states = ["Unknown", "Missing", "Waiting", "Matched", "SetAside"];
const shownAtOnce = 50;

export function moneyPage(sites) {
  return {
    name: "money",
    title: "money",
    open(page, [method = "Card", from = null, to = null, chosen = null]) {
      if (!methods.includes(method)) method = "Card";
      let info = null;
      let asked = 0;
      const place = h("div", { class: "money-place" });
      const [first, last] = [h("input", { type: "date", "aria-label": t("reports.from") }), h("input", { type: "date", "aria-label": t("reports.to") })];
      const go = (which, a, b, state) => { location.hash = `#/money/${[which, a, b, state].filter(Boolean).join("/")}`; };
      for (const input of [first, last]) input.addEventListener("change", () => { if (first.value && last.value) go(method, first.value, last.value, chosen); });
      show(page,
        h("div", { class: "groups" }, methods.map(m => h("button", { type: "button", "aria-pressed": m === method ? "true" : "false", onclick: () => go(m, from, to) }, t(`method.${m}`)))),
        h("div", { class: "pair" }, first, last), place);
      read().catch(problem);
      return { update: read };

      async function read() {
        // What is matched can be thousands of payments, so it is only fetched for whoever wants to see it.
        const withMatched = chosen === "Matched";
        const mine = ++asked;
        const answer = await api.ask("ReadSettlements", { method, from, to, withMatched });

        // An older question can be answered later than a newer one.
        if (mine !== asked) return;
        info = answer;
        [first.value, last.value] = [from, to] = [info.from, info.to];
        draw();
      }

      function draw() {
        const totals = new Map([...info.payments, ...info.money.filter(m => m.status !== "Matched")].map(total => [total.status, total]));
        const state = states.includes(chosen) ? chosen : states.find(s => totals.has(s)) ?? "Waiting";
        const terms = info.terms.find(term => term.startsOn <= info.today);
        show(place,
          h("div", { class: "tiles" }, states.map(s => tile(s, totals.get(s), s === state))),
          h("div", { class: "actions" },
            h("button", { type: "button", class: "main", onclick: () => openImport(method, read) }, t("money.import")),
            h("button", { type: "button", onclick: enter }, t("money.enter")),
            h("button", { type: "button", onclick: change }, t("money.terms"))),
          h("p", { class: "hint" }, terms ? termsText(terms) : t("money.no-terms")),
          h("section", {}, h("h1", {}, t(`money:${state}`)), h("p", { class: "hint" }, t(`money:${state}-explain`)), list(state)));
      }

      function tile(state, total, isChosen) {
        const isBad = total && (state === "Unknown" || state === "Missing");
        return h("button", { type: "button", class: isBad ? "tile bad" : "tile", "aria-pressed": isChosen ? "true" : "false", onclick: () => { chosen = state; history.replaceState(null, "", `#/money/${method}/${from}/${to}/${state}`); state === "Matched" ? read().catch(problem) : draw(); } },
          h("span", {}, t(`money:${state}`)), h("strong", {}, total?.count ?? 0), h("small", {}, money(total?.amount ?? "0")));
      }

      function list(state) {
        const rows = state === "Missing" || state === "Waiting"
          ? info.expected.filter(p => p.status === state).map(p => h("div", { class: "row" }, h("div", {}, h("strong", {}, money(p.amount)), billText(p))))
          : info.received.filter(m => m.status === state && (state !== "Matched" || (m.payment.date >= from && m.payment.date <= to))).map(receivedRow);
        const box = h("div", { class: "rows money-list" });
        const next = h("button", { type: "button", onclick: more }, t("money.more"));
        let count = 0;
        more();
        return rows.length ? [box, next] : h("p", { class: "empty" }, t("reports.empty"));

        // A month can have thousands. Nobody reads them all, and a phone would be slow.
        function more() {
          box.append(...rows.slice(count, count += shownAtOnce));
          next.hidden = count >= rows.length;
        }
      }

      function receivedRow(m) {
        const open = { Unknown: decide, Matched: undo, SetAside: bringBack }[m.status];
        const aside = m.status === "Unknown" ? m.candidates.length > 0 && h("span", {}, t(m.candidates.length === 1 ? "money.one-possible" : "money.possible", { count: m.candidates.length }))
          : m.status === "SetAside" ? h("bdi", {}, m.lastDecision.reason) : null;
        return h("button", { type: "button", class: "row", onclick: () => open(m) },
          h("div", {}, h("strong", {}, money(m.amount)), h("small", {}, arrivalText(m)), m.payment && billText(m.payment)), aside);
      }

      function billText(p) {
        const site = sites.length > 1 && sites.find(s => s.siteId === p.siteId)?.name;
        return h("small", {}, t("money.bill"), " ", h("bdi", {}, p.invoiceNumber), " · ", h("bdi", {}, dayText(p.date)), p.reference && [" · ", h("bdi", {}, p.reference)], site && [" · ", h("bdi", {}, site)]);
      }

      // A person decides. If nothing fits, the open payments with the nearest amount come first.
      function decide(m) {
        const others = info.expected.filter(p => p.status !== "Matched" && !m.candidates.some(c => c.documentId === p.documentId && c.position === p.position));
        const far = p => Math.abs(toPaisa(p.amount) - toPaisa(m.amount));
        others.sort((a, b) => far(a) - far(b));
        const reason = h("input", { required: true, minlength: 3, maxlength: 200, autocomplete: "off" });
        openSheet(money(m.amount), close => {
          const choice = p => h("button", { type: "button", class: "row choice", onclick: action(async () => {
            await api.send("MatchSettlement", { settlementId: m.settlementId, documentId: p.documentId, position: p.position });
            close();
            say(t("money.saved"));
            await read();
          }, problem) }, h("div", {}, h("strong", {}, money(p.amount)), billText(p)));
          const near = h("div", { class: "rows" }, others.slice(0, 20).map(choice));
          return [
            h("p", {}, arrivalText(m)),
            m.candidates.length > 0 && h("section", {}, h("h1", {}, t("money.which-bill")), h("div", { class: "rows" }, m.candidates.map(choice))),
            others.length > 0 && h("details", { open: m.candidates.length === 0 }, h("summary", {}, t("money.other-bills")), near),
            h("form", { onsubmit: action(async () => {
              await api.send("SetSettlementAside", { settlementId: m.settlementId, reason: reason.value.trim() });
              close();
              say(t("money.saved"));
              await read();
            }, problem) }, field(t("money.what"), reason, t("money.what-hint")), h("button", {}, t("money.set-aside"))),
          ];
        });
      }

      function undo(m) {
        const kept = toPaisa(m.payment.amount) - toPaisa(m.amount);
        const by = m.matchedBy === "Person" ? t("money.by-person", { name: m.lastDecision.person }) : t(`money.by-${m.matchedBy}`);
        openSheet(money(m.amount), close => [
          h("p", {}, arrivalText(m)),
          h("dl", {}, h("dt", {}, t("money.bill")), h("dd", {}, h("bdi", {}, m.payment.invoiceNumber)), h("dt", {}, t("column.BusinessDate")), h("dd", {}, h("bdi", {}, dayText(m.payment.date))),
            h("dt", {}, t("column.Amount")), h("dd", {}, money(m.payment.amount)), kept !== 0 && [h("dt", {}, t("money.kept")), h("dd", {}, rupees(kept))]),
          h("p", { class: "hint" }, by),
          h("button", { type: "button", class: "danger", onclick: action(async () => {
            await api.send("UndoSettlementMatch", { settlementId: m.settlementId });
            close();
            await read();

            // When only one other bill was possible, the money belongs to that one now.
            const now = info.received.find(r => r.settlementId === m.settlementId)?.payment;
            say(now ? t("money.moved", { number: now.invoiceNumber }) : t("money.undone"));
          }, problem) }, t("money.undo"))]);
      }

      function bringBack(m) {
        openSheet(money(m.amount), close => [
          h("p", {}, arrivalText(m)), h("p", {}, h("bdi", {}, m.lastDecision.reason)), h("p", { class: "hint" }, t("money.by-person", { name: m.lastDecision.person })),
          h("button", { type: "button", onclick: action(async () => {
            await api.send("BringSettlementBack", { settlementId: m.settlementId });
            close();
            await read();
          }, problem) }, t("money.bring-back"))]);
      }

      function enter() {
        const date = h("input", { type: "date", required: true, value: info.today });
        const amount = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr" });
        const reference = h("input", { maxlength: 60, autocomplete: "off", dir: "ltr" });
        openSheet(t("money.enter"), close => h("form", { onsubmit: action(async () => {
          const paisa = readAmount(amount.value);
          if (paisa === null) return say(t("refused:settlement.amount-missing"), "bad");
          await api.send("EnterSettlement", { method, date: date.value, amount: fromPaisa(paisa), reference: reference.value.trim() || null });
          close();
          say(t("money.saved"));
          await read();
        }, problem) }, field(t("money.date"), date), field(t("column.Amount"), amount), field(t("money.reference"), reference, t("money.reference-hint")), h("button", { class: "main" }, t("save"))));
      }

      function change() {
        const now = info.terms[0] ?? { feePercent: "0", fixedFee: "0", normalDays: 3 };
        const starts = h("input", { type: "date", required: true, value: info.today });
        const percent = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr", value: Number(now.feePercent) });
        const fixed = h("input", { required: true, inputmode: "decimal", autocomplete: "off", dir: "ltr", value: Number(now.fixedFee) });
        const days = h("input", { required: true, type: "number", min: 0, max: 30, value: now.normalDays });
        openSheet(t("money.terms"), close => [
          h("p", { class: "hint" }, t("money.terms-hint")),
          h("form", { onsubmit: action(async () => {
            const fee = readAmount(fixed.value);
            if (fee === null || !/^\d{1,2}(\.\d{1,4})?$/.test(percent.value.trim())) return say(t("refused:settlement.fee-invalid"), "bad");
            await api.send("SaveSettlementTerms", { method, startsOn: starts.value, feePercent: percent.value.trim(), fixedFee: fromPaisa(fee), normalDays: Number(days.value) });
            close();
            say(t("money.saved"));
            await read();
          }, problem) }, field(t("money.starts"), starts), h("div", { class: "pair" }, field(t("money.percent"), percent), field(t("money.fixed"), fixed)), field(t("money.days"), days), h("button", { class: "main" }, t("save"))),
          info.terms.length > 0 && h("ul", { class: "plain" }, info.terms.map(term => h("li", {}, termsText(term)))),
        ]);
      }
    },
  };
}

// People type amounts as they are printed, with commas. More than a billion is a mistake.
function readAmount(text) {
  const paisa = toPaisa(text.replaceAll(",", ""));
  return paisa === null || Math.abs(paisa) > 1e11 ? null : paisa;
}

const arrivalText = m => [t("money.arrived"), " ", h("bdi", {}, dayText(m.date)), m.reference && [" · ", h("bdi", {}, m.reference)]];

const termsText = term => t("money.terms-now", { date: dayText(term.startsOn), percent: Number(term.feePercent), fixed: rupees(toPaisa(term.fixedFee)), days: term.normalDays });
