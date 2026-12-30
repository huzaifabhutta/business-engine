// Any report of the engine or of a module, for a day or a period. New reports appear here without a change to this page.

import * as api from "./api.js";
import { count, rupees, toPaisa, toThousandths } from "./amounts.js";
import { dayChart } from "./chart.js";
import { h, say, show } from "./dom.js";
import { addDays, dayText } from "./parts.js";
import { explain, isKnown, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const titleOf = name => isKnown(`report.${name}`) ? t(`report.${name}`) : name;

// These hold IDs, which mean nothing to a person. With several places, they come back as names.
const hiddenColumns = ["SiteId", "VariantId"];

// What people look for first. The table says the same in its last row.
const headlines = ["Total", "Quantity", "Net", "Tax"];

export function reportsPage(site, hidden = []) {
  return {
    name: "reports",
    title: "reports",
    roles: ["Manager", "Owner"],
    open(page, [name = "SalesSummary", from, to]) {
      const list = h("div", { class: "groups report-names" });
      const oneList = h("select", { class: "report-names", "aria-label": t("reports.which"), onchange: () => go(oneList.value, from, to) });
      let chosenDay = null;
      const quick = h("div", { class: "groups" });
      const place = h("div", {});
      const [first, last] = [h("input", { type: "date", "aria-label": t("reports.from") }), h("input", { type: "date", "aria-label": t("reports.to") })];
      const go = (which, a, b) => { location.hash = `#/reports/${encodeURIComponent(which)}/${a}/${b}`; };
      for (const input of [first, last]) input.addEventListener("change", () => { if (first.value && last.value) go(name, first.value, last.value); });
      show(page, h("section", {}, list, oneList, h("div", { class: "filters" }, quick, first, last)), h("section", {}, h("h1", {}, titleOf(name)), place));
      open().catch(problem);
      return { update: type => type === null || /^(sale|day|cash)\./.test(type) ? read() : null };

      async function open() {
        const [reports, day] = await Promise.all([api.ask("ListReports"), api.ask("ReadOpenDay")]);
        const today = day.businessDate;
        from ??= today;
        to ??= today;
        first.value = from;
        last.value = to;
        const known = reports.filter(r => !hidden.includes(r.name));
        show(oneList, known.map(r => h("option", { value: r.name, selected: r.name === name }, titleOf(r.name))));
        show(list, known.map(r => h("button", { type: "button", "aria-pressed": r.name === name ? "true" : "false", onclick: () => go(r.name, from, to) }, titleOf(r.name))));
        const periods = { "reports.today": [today, today], "reports.yesterday": [addDays(today, -1), addDays(today, -1)], "reports.week": [addDays(today, -6), today], "reports.month": [`${today.slice(0, 8)}01`, today] };
        show(quick, Object.entries(periods).map(([key, [a, b]]) =>
          h("button", { type: "button", "aria-pressed": a === from && b === to ? "true" : "false", onclick: () => go(name, a, b) }, t(key))));
        await read();
      }

      async function read() {
        if (!from) return;
        const table = await api.ask("RunReport", { name, siteIds: [api.device().siteId], from, to });
        show(place, table.rows.length ? h("div", { class: "report-parts" }, chart(table), figures(table), draw(table)) : h("p", { class: "empty" }, t("reports.empty")));
      }

      // Only for reports about days, not about the persons or the ways of paying of each day.
      function chart({ columns, rows }) {
        const shown = columns.filter(c => !hiddenColumns.includes(c.name));
        const [day, total] = ["Date", "Money"].map(kind => columns.findIndex(c => c.kind === kind && (kind === "Date" || c.name === "Total")));
        if (day < 0 || total < 0 || shown.some(c => c.kind !== "Date" && !isNumber(c))) return null;
        const amounts = new Map();
        for (const row of rows) amounts.set(row[day], (amounts.get(row[day]) ?? 0) + toPaisa(row[total]));
        return dayChart({ title: t("reports.each-day"), from, to, amounts, chosen: chosenDay, choose: picked => { chosenDay = picked; } });
      }
    },
  };

  function figures({ columns, rows }) {
    const found = headlines.map(name => columns.findIndex(c => c.name === name && isSummed(c))).filter(i => i >= 0);
    return found.length > 0 && h("dl", { class: "figures" }, found.map(i => h("div", {}, h("dt", {}, t(`column.${columns[i].name}`)),
      h("dd", {}, sumText(rows.map(row => row[i]), columns[i].kind)))));
  }

  function draw({ columns, rows }) {
    const shown = columns.map((column, i) => ({ ...column, i })).filter(c => !hiddenColumns.includes(c.name));
    const head = c => h("th", { scope: "col", class: isNumber(c) ? "number" : null }, isKnown(`column.${c.name}`) ? t(`column.${c.name}`) : c.name);
    return h("div", { class: "report" }, h("table", {},
      h("thead", {}, h("tr", {}, shown.map(head))),
      h("tbody", {}, rows.map(row => h("tr", {}, shown.map(c => h("td", { class: isNumber(c) ? "number" : null }, cell(row[c.i], c)))))),
      rows.length > 1 && h("tfoot", {}, h("tr", {}, shown.map((c, i) => h("td", { class: isNumber(c) ? "number" : null },
        isSummed(c) ? sumText(rows.map(r => r[c.i]), c.kind) : i === 0 && t("pay.total")))))));
  }

  function cell(value, column) {
    if (value === null) return "–";
    if (column.kind === "Money") return rupees(toPaisa(value));
    if (column.kind === "Quantity") return count(value);
    if (column.kind === "Percent") return `${count(value)}%`;
    if (column.kind === "Minutes") return t("minutes", { count: count(value) });
    if (column.kind === "Date") return h("bdi", {}, dayText(value));
    if (column.kind === "Person") return site.staff.find(s => s.userId === value)?.name ?? "–";
    if (column.name === "PaymentMethod") return t(`method.${value.split(".")[1]}`);
    if (column.name === "Weekday") return t(`weekday.${value}`);
    if (column.name === "Exception") return t(`exception.${value}`);
    return column.name === "Channel" && isKnown(value) ? t(value) : value;
  }
}

// One bill can have several items, so their numbers of bills say nothing together.
const isSummed = column => column.name !== "OnBills" && (column.kind === "Money" || column.kind === "Quantity");
const isNumber = column => ["Money", "Quantity", "Percent", "Minutes"].includes(column.kind);
const sumText = (values, kind) => kind === "Money" ? rupees(sum(values, kind)) : count(sum(values, kind) / 1000);

// Counted in whole paisa or thousandths. A quantity can be below zero after returns.
function sum(values, kind) {
  const whole = value => kind === "Money" ? toPaisa(value) : value.startsWith("-") ? -toThousandths(value.slice(1)) : toThousandths(value);
  return values.reduce((all, value) => all + (value === null ? 0 : whole(value)), 0);
}
