// All reports by subject, and one of them for a day or a period. New reports of the engine or of a module appear here by themselves.

import { useCallback } from "react";
import { toPaisa } from "../../../Pages/shared/amounts.js";
import * as api from "../../../Pages/shared/api.js";
import { addDays } from "../../../Pages/shared/parts.js";
import type { Guide } from "../reports";
import { useChanges } from "../shared/changes";
import { ask, database, type Site } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t, type Word } from "../shared/words";
import { type Bar, BarChart } from "./BarChart";
import { downloadReport } from "./export";
import { cellText, columnsOf, columnTitle, isNumber, isSummed, type Placed, reportTitle, sumText, type Table } from "./table";

/** The address of the list, which can have a period too. */
const All = "all";

export const addressOf = (name: string, from: string, to: string): string => `#/reports/${encodeURIComponent(name)}/${from}/${to}`;

interface Period { from: string; to: string }

interface ReportsPageProps extends Partial<Period> { site: Site; guide: Guide; name: string | null }

export function ReportsPage({ site, guide, name, from, to }: ReportsPageProps) {
  const [start] = useAnswer(async () => {
    const [reports, day] = await Promise.all([ask("ListReports"), ask("ReadOpenDay")]);
    return { names: reports.map(r => r.name).filter(n => !guide.hiddenReports?.includes(n)), today: day.businessDate };
  });
  if (!start) return null;
  const period = { from: from ?? start.today, to: to ?? start.today };
  const page = name ?? All;
  return page === All
    ? <><h1>{t("reports")}</h1><Periods page={All} period={period} today={start.today} /><Subjects names={start.names} guide={guide} period={period} /></>
    : <Report key={page} site={site} name={page} period={period} today={start.today} />;
}

const go = (page: string, { from, to }: Period) => { location.hash = addressOf(page, from, to); };

function Periods({ page, period, today }: { page: string; period: Period; today: string }) {
  const yesterday = addDays(today, -1);
  const periods: [Word, Period][] = [
    ["reports.today", { from: today, to: today }], ["reports.yesterday", { from: yesterday, to: yesterday }],
    ["reports.week", { from: addDays(today, -6), to: today }], ["reports.month", { from: `${today.slice(0, 8)}01`, to: today }],
  ];

  // Half a date is no date yet.
  const change = (next: Period) => { if (next.from && next.to) go(page, next); };
  return (
    <div className="filters">
      <div className="groups">
        {periods.map(([word, one]) => (
          <button key={word} type="button" aria-pressed={one.from === period.from && one.to === period.to} onClick={() => go(page, one)}>{t(word)}</button>
        ))}
      </div>
      <input type="date" aria-label={t("reports.from")} defaultValue={period.from} onChange={event => change({ ...period, from: event.target.value })} />
      <input type="date" aria-label={t("reports.to")} defaultValue={period.to} onChange={event => change({ ...period, to: event.target.value })} />
    </div>
  );
}

const subjects = ["sales", "items", "operations", "payments", "tax", "other"] as const;
type Subject = typeof subjects[number];

const subjectOf: Record<string, Subject> = {
  SalesSummary: "sales", SalesByHour: "sales", SalesByItem: "items", Stock: "items", Exceptions: "operations", DailyClosing: "payments", Payments: "payments", UnmatchedMoney: "payments", Tax: "tax",
};

function Subjects({ names, guide, period }: { names: string[]; guide: Guide; period: Period }) {
  const placed = (name: string): Subject => {
    const wanted = { ...subjectOf, ...guide.reportSubjects }[name];
    return subjects.find(s => s === wanted) ?? "other";
  };
  return (
    <div className="subjects">
      {subjects.map(subject => {
        const mine = names.filter(name => placed(name) === subject);
        return mine.length > 0 && (
          <section key={subject}>
            <h2>{t(`reports.subject.${subject}`)}</h2>
            <div className="rows">{mine.map(name => <a key={name} className="row" href={addressOf(name, period.from, period.to)}>{reportTitle(name)}</a>)}</div>
          </section>
        );
      })}
    </div>
  );
}

function Report({ site, name, period, today }: { site: Site; name: string; period: Period; today: string }) {
  const { from, to } = period;
  const [table, readAgain] = useAnswer(() => ask("RunReport", { name, siteIds: [api.device().siteId], from, to }));
  useChanges(change => change === null || /^(sale|day|cash)\./.test(change) ? readAgain() : null);
  const save = useCallback(() => { if (table) downloadReport(name, from, to, table); }, [name, from, to, table]);
  const hasRows = table !== null && table.rows.length > 0;
  return (
    <>
      <div className="report-head">
        <a className="back" href={addressOf(All, from, to)}>{t("reports.all")}</a>
        <h1>{reportTitle(name)}</h1>
        <p className="on-paper">{database()?.isTest && <strong>{t("environment.notice")} </strong>}{site.businessName}, {site.siteName} · <bdi>{dayText(from)}</bdi>{from !== to && <> – <bdi>{dayText(to)}</bdi></>}</p>
        <div className="actions">
          <button type="button" disabled={!hasRows} onClick={save}>{t("reports.export")}</button>
          <button type="button" disabled={!hasRows} onClick={() => window.print()}>{t("reports.print")}</button>
        </div>
      </div>
      <Periods page={name} period={period} today={today} />
      {table && (hasRows
        ? <div className="report-parts"><DayChart table={table} period={period} /><Figures table={table} /><Rows table={table} /></div>
        : <p className="empty">{t("reports.empty")}</p>)}
    </>
  );
}

// More bars than this are too thin to touch.
const MostDays = 92;

// Only for reports about days, not about the persons or the ways of paying of each day.
function DayChart({ table, period }: { table: Table; period: Period }) {
  const columns = columnsOf(table);
  const day = columns.find(c => c.kind === "Date");
  const total = columns.find(c => c.kind === "Money" && c.name === "Total");
  if (!day || !total || columns.some(c => c.kind !== "Date" && !isNumber(c))) return null;
  const amounts = new Map<string, number>();
  for (const row of table.rows) amounts.set(String(row[day.place]), (amounts.get(String(row[day.place])) ?? 0) + (toPaisa(String(row[total.place])) ?? 0));

  // Days without sales are shown too, as nothing.
  const bars: Bar[] = [];
  for (let date = period.from; date <= period.to; date = addDays(date, 1)) {
    if (bars.length === MostDays) return null;
    const text = dayText(date);
    bars.push({ key: date, name: text, short: <>{text.slice(0, 2)}<span>{text.slice(2, 5)}</span></>, amount: amounts.get(date) ?? 0 });
  }

  return <BarChart title={t("reports.each-day")} bars={bars} />;
}

// What people look for first. The table says the same in its last row.
const headlines = ["Total", "Quantity", "Net", "Tax"];

function Figures({ table }: { table: Table }) {
  const columns = columnsOf(table);
  const found = headlines.map(name => columns.find(c => c.name === name && isSummed(c))).filter((c): c is Placed => c !== undefined);
  return found.length > 0 && <dl className="figures">{found.map(c => <div key={c.name}><dt>{columnTitle(c)}</dt><dd>{sumText(table.rows, c)}</dd></div>)}</dl>;
}

function Rows({ table }: { table: Table }) {
  const columns = columnsOf(table);
  const look = (column: Placed) => isNumber(column) ? "number" : undefined;
  return (
    <div className="report">
      <table>
        <thead><tr>{columns.map(c => <th key={c.name} scope="col" className={look(c)}>{columnTitle(c)}</th>)}</tr></thead>
        <tbody>{table.rows.map((row, i) => <tr key={i}>{columns.map(c => <td key={c.name} className={look(c)}><bdi>{cellText(row[c.place] ?? null, c)}</bdi></td>)}</tr>)}</tbody>
        {table.rows.length > 1 && <tfoot><tr>{columns.map((c, i) => <td key={c.name} className={look(c)}>{isSummed(c) ? sumText(table.rows, c) : i === 0 && t("pay.total")}</td>)}</tr></tfoot>}
      </table>
    </div>
  );
}
