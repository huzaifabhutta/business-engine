// What works and what does not, in plain sentences. Each one opens the report that shows the same figures.

import * as api from "./api.js";
import { count, rupees, toPaisa } from "./amounts.js";
import { h, say, show } from "./dom.js";
import { dayText } from "./parts.js";
import { explain, isKnown, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const lengths = { 4: "findings.four-weeks", 1: "findings.one-week" };
const tones = ["Bad", "Good", "Notice"];

export function findingsPage(instead = {}) {
  return {
    name: "findings",
    title: "findings",
    roles: ["Manager", "Owner"],
    open(page, [chosen, to = null]) {
      const weeks = chosen === "1" ? 1 : 4;
      const place = h("div", { class: "findings" });
      show(page, h("div", { class: "groups" }, [4, 1].map(length =>
        h("button", { type: "button", "aria-pressed": length === weeks ? "true" : "false", onclick: () => { location.hash = `#/findings/${length}`; } }, t(lengths[length])))), place);
      read().catch(problem);

      // Sales of today change nothing here. What an owner sees far away can still be arriving.
      return { update: type => type === null ? read() : null };

      async function read() {
        const list = await api.ask("ReadFindings", { siteId: api.device().siteId, weeks, to });
        const known = list.findings.filter(isSayable);
        show(place, summary(list, weeks), tones.map(tone => section(tone, known.filter(f => f.tone === tone), list, instead)),
          known.length === 0 && h("p", { class: "empty" }, t("findings.nothing")));
      }
    },
  };
}

// A module can be newer than these pages. Then it is better to say nothing than to show its name.
export const isSayable = finding => isKnown(`finding.${finding.name}`);

function summary(list, weeks) {
  const reason = list.comparison !== "Compared" && t(`findings.${list.comparison}`);
  return h("section", { class: "findings-summary" },
    h("p", {}, t("findings.period", { from: isolate(dayText(list.from)), to: isolate(dayText(list.to)) })),
    h("dl", { class: "figures" },
      h("div", {}, h("dt", {}, t("findings.sold")), h("dd", {}, rupees(toPaisa(list.total)))),
      list.earlierTotal !== null && h("div", {}, h("dt", {}, t("findings.sold-before", { weeks: t(lengths[weeks]) })), h("dd", {}, rupees(toPaisa(list.earlierTotal))))),
    !list.isComplete && h("p", { class: "warning" }, t("findings.not-complete")),
    reason && h("p", { class: "warning" }, reason));
}

function section(tone, findings, list, instead) {
  return findings.length > 0 && h("section", { class: `tone-${tone.toLowerCase()}` },
    h("h1", {}, t(`findings.${tone}`)), h("div", { class: "rows" }, findings.map(finding => sentence(finding, list, instead))));
}

export function sentence(finding, { from, to, bills }, instead = {}) {
  const report = instead[finding.report] ?? finding.report;
  const values = {
    subject: subjectOf(finding), value: amount(finding.value, finding.kind), bills,
    compared: finding.compared === null ? "" : amount(finding.compared, finding.kind),
  };
  return h("a", { class: "row", href: `#/reports/${encodeURIComponent(report)}/${from}/${to}` },
    h("span", {}, h("strong", {}, t(`finding.${finding.name}`, values)), h("small", {}, t(`finding.${finding.name}.figures`, values))));
}

// A name can be written in the other direction than the sentence around it.
export const isolate = text => `\u2068${text}\u2069`;

function subjectOf({ subject }) {
  if (subject === null) return "";
  const [weekday, hour] = subject.split(" ");
  if (!isKnown(`weekday.${weekday}`)) return isolate(subject);
  const day = t(`weekday.${weekday}`);
  if (hour === undefined) return day;
  const clock = one => isolate(`${String(one % 24).padStart(2, "0")}:00`);

  // What is sold after midnight belongs to the evening before.
  return t(Number(hour) < 6 ? "findings.night" : "findings.hours", { day, from: clock(Number(hour)), to: clock(Number(hour) + 2) });
}

function amount(value, kind) {
  if (kind === "Money") return rupees(toPaisa(value));
  if (kind === "Percent") return isolate(`${count(value)}%`);
  return kind === "Minutes" ? t("minutes", { count: count(value) }) : count(value);
}
