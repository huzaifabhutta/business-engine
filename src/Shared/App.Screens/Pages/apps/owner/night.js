// What an owner wants to know in the evening: how much came in, is cash missing, and can I believe these figures?

import * as api from "../../shared/api.js";
import { rupees, toPaisa } from "../../shared/amounts.js";
import { h, say, show } from "../../shared/dom.js";
import { isolate, isSayable, tell } from "../../shared/findings.js";
import { addDays, dateAndTime, dayText } from "../../shared/parts.js";
import { explain, t } from "../../shared/words.js";

const problem = error => say(explain(error), "bad");
const sumOf = (sites, name) => sites.reduce((sum, site) => sum + toPaisa(site[name]), 0);

export function nightPage(sites, goTo, instead) {
  return {
    name: "night",
    title: "night",
    open(page, [day = null]) {
      const place = h("div", { class: "nights" });
      const date = h("input", { type: "date", "aria-label": t("bills.day"), onchange: () => { if (date.value) go(date.value); } });
      const go = to => { location.hash = `#/night/${to}`; };
      const step = (by, sign, words) => h("button", { type: "button", class: "round", "aria-label": t(words), onclick: () => { if (date.value) go(addDays(date.value, by)); } }, sign);
      show(page, h("div", { class: "day-choice" }, step(-1, "‹", "night.before"), date, step(1, "›", "night.after")), place);
      read().catch(problem);
      return { update: read };

      async function read() {
        const night = await api.ask("ReadNight", { date: day });
        date.value = night.date;
        const missing = new Map(night.sites.map(site => [site.siteId, h("div", { class: "missing-money" })]));
        const weeks = new Map(day === null ? night.sites.filter(hasWeek).map(site => [site, h("section", { class: "last-week" })]) : []);
        show(place, night.sites.length > 1 && together(night.sites), night.sites.map(site => card(site, night.date, missing.get(site.siteId), weeks.get(site))));

        // Comparing a month of payments, or two weeks of sales, takes longer than the figures of one day, so it comes afterwards.
        await Promise.all([
          api.ask("ReadMissingMoney", { date: night.date }).then(late => {
            for (const [siteId, box] of missing) show(box, late.filter(m => m.siteId === siteId).map(m => lateMoney(m, night.date)));
          }),
          ...[...weeks].map(async ([site, box]) => show(box, lastWeek(site, await api.ask("ReadFindings", { siteId: site.siteId, weeks: 1, to: site.lastSunday })))),
        ]);
      }
    },
  };

  function together(all) {
    const open = all.filter(s => !s.isComplete).length;
    return h("article", { class: open ? "night" : "night final" },
      h("div", { class: "night-head" }, h("h2", {}, t("night.together")), h("span", { class: "badge" }, open ? t("night.not-final", { count: open }) : t("night:Complete"))),
      h("strong", { class: "night-total" }, rupees(sumOf(all, "total"))),
      h("dl", {}, h("dt", {}, t("column.Bills")), h("dd", {}, all.reduce((sum, s) => sum + s.bills, 0))));
  }

  function lateMoney({ method, from, payments, amount }, date) {
    return h("a", { class: "warning", href: `#/money/${method}/${from}/${date}/Missing` },
      t("night.missing", { method: t(`method.${method}`), count: payments }), " ", h("b", {}, rupees(toPaisa(amount))));
  }

  // Nothing can be said about a site that never sent anything, and its card says so already.
  function hasWeek(site) {
    return site.lastHeardAt !== null && sites.some(s => s.siteId === site.siteId);
  }

  function lastWeek(site, list) {
    const known = list.findings.filter(isSayable);
    const first = tone => known.find(f => f.tone === tone);
    const most = [first("Bad"), first("Good")].filter(Boolean);
    const lines = (most.length > 0 ? most : [first("Notice")].filter(Boolean)).map(finding => {
      const { title, figures, address } = tell(finding, list, instead);
      const link = h("a", { class: "row", href: address }, h("span", {}, h("strong", {}, title), h("small", {}, figures)));

      // It can be about another site than the one that is chosen above.
      link.onclick = event => { event.preventDefault(); goTo(site.siteId, address); };
      return h("div", { class: `tone-${finding.tone.toLowerCase()}` }, link);
    });
    return [
      h("h3", {}, t("night.last-week")), h("small", {}, t("findings.period", { from: isolate(dayText(list.from)), to: isolate(dayText(list.to)) })),
      h("strong", { class: "week-total" }, rupees(toPaisa(list.total))),
      !list.isComplete && h("p", { class: "warning" }, t("findings.not-complete")),
      lines.length > 0 && h("div", { class: "findings" }, lines),
      h("button", { type: "button", onclick: () => goTo(site.siteId, `#/findings/1/${list.to}`) }, t("night.last-week-more")),
    ];
  }

  function card(site, date, missing, week) {
    const line = (name, value, kind) => [h("dt", {}, name), h("dd", { class: kind }, value)];
    const unlessZero = (name, value) => toPaisa(value) !== 0 && line(t(name), rupees(toPaisa(value)));
    const difference = site.difference === null ? null : toPaisa(site.difference);
    return h("article", { class: site.isComplete ? "night final" : "night" },
      h("div", { class: "night-head" }, h("h2", {}, site.name), h("span", { class: "badge" }, t(`night:${site.state}`))),
      !site.isComplete && h("p", { class: "warning" }, t(`night:${site.state}-explain`),
        site.lastHeardAt && h("small", {}, t("night.heard"), " ", h("bdi", {}, dateAndTime(site.lastHeardAt)))),
      h("strong", { class: "night-total" }, rupees(toPaisa(site.total))),
      h("dl", {},
        line(t("column.Bills"), site.bills),
        site.payments.map(p => line(t(`method.${p.method}`), rupees(toPaisa(p.amount)))),
        unlessZero("column.Tax", site.tax), unlessZero("column.Discount", site.discount), unlessZero("column.Returns", site.returns), unlessZero("column.PaidOut", site.paidOut),
        site.expected !== null && line(t("night.expected"), rupees(toPaisa(site.expected))),
        site.counted !== null && line(t("night.counted"), rupees(toPaisa(site.counted))),
        difference !== null && line(t("column.Difference"), differenceText(difference), difference < 0 ? "missing" : null)),
      missing,
      site.exceptions.length > 0 && [h("h3", {}, t("night.notice")), h("ul", { class: "plain" }, site.exceptions.map(e =>
        h("li", {}, h("span", {}, h("bdi", {}, e.person), " · ", t(`exception.${e.kind}`), e.count > 1 && [" ", h("bdi", { dir: "ltr" }, `× ${e.count}`)], e.approver && [", ", t("night.approved-by", { name: e.approver })]),
          toPaisa(e.amount) !== 0 && h("b", {}, rupees(toPaisa(e.amount))))))],
      sites.some(s => s.siteId === site.siteId) && h("button", { type: "button", onclick: () => goTo(site.siteId, `#/reports/SalesSummary/${date}/${date}`) }, t("night.reports")),
      week);
  }
}

function differenceText(paisa) {
  if (paisa === 0) return t("cash.exact");
  return t(paisa < 0 ? "cash.missing" : "cash.too-much", { amount: rupees(Math.abs(paisa)) });
}
