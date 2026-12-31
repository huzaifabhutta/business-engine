// All reports by subject, and beside them the one that is open. New reports of the engine or of a module appear here by themselves.

import { useState } from "react";
import type { Guide } from "../reports";
import { ask, type Site } from "../shared/engine";
import { useAnswer } from "../shared/useAnswer";
import { useMedia } from "../shared/useMedia";
import { t } from "../shared/words";
import { type Comparison, isComparison, possible, usualComparison } from "./compare";
import type { Period } from "./Periods";
import { ReportView } from "./ReportView";
import { reportTitle } from "./table";

/** The address of the list alone, which can have a period too. */
const All = "all";

export const addressOf = (name: string, from: string, to: string, comparison?: Comparison): string => `#/reports/${encodeURIComponent(name)}/${from}/${to}${comparison ? `/${comparison}` : ""}`;

interface ReportsPageProps extends Partial<Period> { site: Site; guide: Guide; name: string | null; compared: string | undefined }

export function ReportsPage({ site, guide, name, from, to, compared }: ReportsPageProps) {
  const isWide = useMedia("(min-width: 901px)");
  const [start] = useAnswer(async () => {
    const [reports, day] = await Promise.all([ask("ListReports"), ask("ReadOpenDay")]);
    return { names: reports.map(r => r.name).filter(n => !guide.hiddenReports?.includes(n)), today: day.businessDate };
  });
  if (!start) return null;
  const period = { from: from ?? start.today, to: to ?? start.today };
  const chosen = isComparison(compared) && possible(period).includes(compared) ? compared : undefined;
  const bySubject = subjects.map(subject => ({ subject, names: start.names.filter(one => subjectOfReport(one, guide) === subject) })).filter(one => one.names.length > 0);

  // Beside the list there is room for a report from the beginning.
  const open = name !== null && name !== All ? name : isWide ? bySubject[0]?.names[0] ?? null : null;
  const addressIn = (report: string) => addressOf(report, period.from, period.to, chosen);
  return (
    <>
      {(isWide || !open) && <ReportList isWide={isWide} bySubject={bySubject} open={open} addressIn={addressIn} />}
      {open && (
        <ReportView key={open} site={site} name={open} period={period} today={start.today} comparison={chosen ?? usualComparison(period, start.today)} back={isWide ? null : addressIn(All)}
          go={(next, comparison) => { location.hash = addressOf(open, next.from, next.to, comparison ?? chosen); }} />
      )}
    </>
  );
}

const subjects = ["sales", "items", "operations", "payments", "tax", "other"] as const;
type Subject = typeof subjects[number];

const subjectOf: Record<string, Subject> = {
  SalesSummary: "sales", SalesByHour: "sales", SalesByItem: "items", Stock: "items", Exceptions: "operations", DailyClosing: "payments", Payments: "payments", UnmatchedMoney: "payments", Tax: "tax",
};

export function subjectOfReport(name: string, guide: Guide): Subject {
  const wanted = { ...subjectOf, ...guide.reportSubjects }[name];
  return subjects.find(s => s === wanted) ?? "other";
}

interface ReportListProps { isWide: boolean; bySubject: { subject: Subject; names: string[] }[]; open: string | null; addressIn: (name: string) => string }

function ReportList({ isWide, bySubject, open, addressIn }: ReportListProps) {
  const [search, find] = useState("");
  const word = search.trim().toLocaleLowerCase();
  const found = bySubject.map(one => ({ ...one, names: one.names.filter(name => reportTitle(name).toLocaleLowerCase().includes(word)) })).filter(one => one.names.length > 0);
  return (
    <div className="report-list">
      {isWide ? <strong>{t("reports")}</strong> : <h1>{t("reports")}</h1>}
      <input type="search" placeholder={t("reports.search")} aria-label={t("reports.search")} value={search} onChange={event => find(event.target.value)} />
      {found.length === 0 && <p className="empty">{t("reports.not-found")}</p>}
      <div className="subjects">
        {found.map(({ subject, names }) => (
          <section key={subject}>
            <h2>{t(`reports.subject.${subject}`)}</h2>
            {names.map(name => <a key={name} href={addressIn(name)} aria-current={name === open ? "page" : undefined}>{reportTitle(name)}</a>)}
          </section>
        ))}
      </div>
    </div>
  );
}
