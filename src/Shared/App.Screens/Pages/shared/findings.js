// What works and what does not, in plain sentences. Each one leads to the report that shows the same figures.

import { count, rupees, toPaisa } from "./amounts.js";
import { isKnown, t } from "./words.js";

// A module can be newer than these pages. Then it is better to say nothing than to show its name.
export const isSayable = finding => isKnown(`finding.${finding.name}`);

/** The sentence, the figures behind it, and the address of its report. "instead" names the reports that a kind of business shows for others. */
export function tell(finding, { from, to, bills }, instead = {}) {
  const report = instead[finding.report] ?? finding.report;
  const values = {
    subject: subjectOf(finding), value: amount(finding.value, finding.kind), bills,
    compared: finding.compared === null ? "" : amount(finding.compared, finding.kind),
  };
  return {
    title: t(`finding.${finding.name}`, values), figures: t(`finding.${finding.name}.figures`, values),
    address: `#/reports/${encodeURIComponent(report)}/${from}/${to}`,
  };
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
