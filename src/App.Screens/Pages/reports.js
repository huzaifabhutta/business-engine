// Any report of the engine or of a module, for a day or a period. New reports appear here without a change to this page.

import * as api from "./api.js";
import { count, rupees, toPaisa, toThousandths } from "./amounts.js";
import { h, say, show } from "./dom.js";
import { addDays, dayText } from "./parts.js";
import { explain, isKnown, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const titleOf = name => isKnown(`report.${name}`) ? t(`report.${name}`) : name;

// These hold IDs, which mean nothing to a person. With several places, they come back as names.
const hiddenColumns = ["SiteId", "VariantId"];

export function reportsPage(site, hidden = []) {
  return {
    name: "reports",
    title: "reports",
    roles: ["Manager", "Owner"],
    open(page, [name = "SalesSummary", from, to]) {
      const list = h("div", { class: "groups" });
      const quick = h("div", { class: "groups" });
      const place = h("div", {});
      const [first, last] = [h("input", { type: "date", "aria-label": t("reports.from") }), h("input", { type: "date", "aria-label": t("reports.to") })];
      const go = (which, a, b) => { location.hash = `#/reports/${encodeURIComponent(which)}/${a}/${b}`; };
      for (const input of [first, last]) input.addEventListener("change", () => { if (first.value && last.value) go(name, first.value, last.value); });
      show(page, h("section", {}, list, h("div", { class: "filters" }, quick, first, last)), h("section", {}, h("h1", {}, titleOf(name)), place));
      open().catch(problem);
      return { update: type => type === null || /^(sale|day|cash)\./.test(type) ? read() : null };

      async function open() {
        const [reports, day] = await Promise.all([api.ask("ListReports"), api.ask("ReadOpenDay")]);
        const today = day.businessDate;
        from ??= today;
        to ??= today;
        first.value = from;
        last.value = to;
        show(list, reports.filter(r => !hidden.includes(r.name)).map(r => h("button", { type: "button", "aria-pressed": r.name === name ? "true" : "false", onclick: () => go(r.name, from, to) }, titleOf(r.name))));
        const periods = { "reports.today": [today, today], "reports.yesterday": [addDays(today, -1), addDays(today, -1)], "reports.week": [addDays(today, -6), today], "reports.month": [`${today.slice(0, 8)}01`, today] };
        show(quick, Object.entries(periods).map(([key, [a, b]]) =>
          h("button", { type: "button", "aria-pressed": a === from && b === to ? "true" : "false", onclick: () => go(name, a, b) }, t(key))));
        await read();
      }

      async function read() {
        if (!from) return;
        const table = await api.ask("RunReport", { name, siteIds: [api.device().siteId], from, to });
        show(place, table.rows.length ? draw(table) : h("p", { class: "empty" }, t("reports.empty")));
      }
    },
  };

  function draw({ columns, rows }) {
    const shown = columns.map((column, i) => ({ ...column, i })).filter(c => !hiddenColumns.includes(c.name));
    const isNumber = c => ["Money", "Quantity", "Percent"].includes(c.kind);
    const head = c => h("th", { scope: "col", class: isNumber(c) ? "number" : null }, isKnown(`column.${c.name}`) ? t(`column.${c.name}`) : c.name);
    const sums = shown.map(c => c.kind === "Money" || c.kind === "Quantity" ? sum(rows.map(r => r[c.i]), c.kind) : null);
    return h("div", { class: "report" }, h("table", {},
      h("thead", {}, h("tr", {}, shown.map(head))),
      h("tbody", {}, rows.map(row => h("tr", {}, shown.map(c => h("td", { class: isNumber(c) ? "number" : null }, cell(row[c.i], c)))))),
      rows.length > 1 && h("tfoot", {}, h("tr", {}, shown.map((c, i) => h("td", { class: isNumber(c) ? "number" : null },
        sums[i] === null ? i === 0 && t("pay.total") : c.kind === "Money" ? rupees(sums[i]) : count(sums[i] / 1000)))))));
  }

  function cell(value, column) {
    if (value === null) return "–";
    if (column.kind === "Money") return rupees(toPaisa(value));
    if (column.kind === "Quantity") return count(value);
    if (column.kind === "Percent") return `${count(value)}%`;
    if (column.kind === "Date") return h("bdi", {}, dayText(value));
    if (column.kind === "Person") return site.staff.find(s => s.userId === value)?.name ?? "–";
    if (column.name === "PaymentMethod") return t(`method.${value.split(".")[1]}`);
    if (column.name === "Exception") return t(`exception.${value}`);
    return column.name === "Channel" && isKnown(value) ? t(value) : value;
  }
}

// Counted in whole paisa or thousandths. A quantity can be below zero after returns.
function sum(values, kind) {
  const whole = value => kind === "Money" ? toPaisa(value) : value.startsWith("-") ? -toThousandths(value.slice(1)) : toThousandths(value);
  return values.reduce((all, value) => all + (value === null ? 0 : whole(value)), 0);
}
