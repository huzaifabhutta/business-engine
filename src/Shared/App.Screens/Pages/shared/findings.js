// What works and what does not, in plain sentences. Each one leads to the report that shows the same figures.

import { count, rupees, toPaisa } from "./amounts.js";
import { isKnown, t } from "./words.js";

// A module can be newer than these pages. Then it is better to say nothing than to show its name.
export const isSayable = finding => isKnown(`finding.${finding.name}`);

/** The heading, the sentence with its figures, how much it changed, and the address of its report. "instead" names the reports that a kind of business shows for others. */
export function tell(finding, { from, to, bills }, instead = {}) {
  const report = instead[finding.report] ?? finding.report;
  const values = {
    subject: subjectOf(finding), value: amount(finding.value, finding.kind), bills,
    
    // An average has paisa that nobody ever paid.
    compared: finding.compared === null ? "" : amount(finding.kind === "Money" ? Math.round(Number(finding.compared)) : finding.compared, finding.kind),
  };
  return {
    title: t(`finding.${finding.name}`, values), figures: t(`finding.${finding.name}.figures`, values),
    address: `#/reports/${encodeURIComponent(report)}/${from}/${to}`,
    report, difference: differenceOf(finding), subject: values.subject,
  };
}

/** How much more or less it is than before, or the figure alone if it is compared with nothing. */
function differenceOf({ value, compared, kind }) {
  if (compared === null) {
    if (kind === "Quantity") return t("findings.orders", { count: count(value) });
    return kind === "Money" && Number(value) < 0 ? isolate(`−${amount(String(value).slice(1), kind)}`) : amount(value, kind);
  }
  const difference = Math.round((Number(value) - Number(compared)) * 100) / 100;
  const size = String(Math.abs(difference));
  const sign = difference < 0 ? "−" : "+";
  if (kind === "Quantity") return t("findings.orders", { count: isolate(sign + size) });
  return kind === "Minutes" ? t("minutes", { count: isolate(sign + size) }) : isolate(sign + amount(size, kind));
}

/** "Often.Discount" and the like are about how somebody works, and not about what is sold. */
export const isAboutPerson = finding => /(^|\.)often\b/i.test(finding.name);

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
