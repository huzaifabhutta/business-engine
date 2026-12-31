// One report: the figure that matters most, how it changed, each day as a bar, and the rows.

import { useCallback, useEffect, useState } from "react";
import { flushSync } from "react-dom";
import { toPaisa } from "../../../Pages/shared/amounts.js";
import * as api from "../../../Pages/shared/api.js";
import { isolate } from "../../../Pages/shared/findings.js";
import { addDays } from "../../../Pages/shared/parts.js";
import { useChanges } from "../shared/changes";
import { ask, database, type Site } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { type Bar, BarChart } from "./BarChart";
import { type Comparison, earlier, isSame, possible, usualPeriods } from "./compare";
import { downloadReport } from "./export";
import type { Period } from "./Periods";
import { Change, changeOf, ReportTable } from "./ReportTable";
import { cellText, columnsOf, columnTitle, isNumber, isSummed, leadOf, type Placed, reportTitle, sumOf, sumText, type Table } from "./table";

interface ReportViewProps {
  site: Site;
  name: string;
  period: Period;
  today: string;
  comparison: Comparison;
  go: (period: Period, comparison?: Comparison) => void;

  /** Back to the list, where it does not stand beside. */
  back: string | null;
}

export function ReportView({ site, name, period, today, comparison, go, back }: ReportViewProps) {
  const { from, to } = period;
  const previous = earlier(period, comparison);
  const about = JSON.stringify([period, previous]);
  const [known, readAgain] = useAnswer(async () => {
    const run = (days: Period) => ask("RunReport", { name, siteIds: [api.device().siteId], ...days });
    const [table, before] = await Promise.all([run(period), previous && run(previous)]);
    return { table, before, about };
  }, undefined, { about });
  useChanges(change => change === null || /^(sale|day|cash)\./.test(change) ? readAgain() : null);
  const isPrinting = usePrinting();

  // The figures of the last period do not stand below the name of the next one.
  const { table, before } = known?.about === about ? known : { table: null, before: null };
  const save = useCallback(() => { if (table) downloadReport(name, from, to, table); }, [name, from, to, table]);
  const hasRows = table !== null && table.rows.length > 0;
  const actions = (
    <div className="actions">
      <button type="button" disabled={!hasRows} onClick={save}>{t("reports.export")}</button>
      <button type="button" disabled={!hasRows} onClick={() => window.print()}>{t("reports.print")}</button>
    </div>
  );
  return (
    <section className="report-view">
      {back && <div className="report-title"><a className="back" href={back}>{t("reports.all")}</a>{actions}</div>}
      <div className="report-bar filters">
        <PeriodChoice period={period} today={today} onChange={next => go(next)} />
        <select aria-label={t("reports.compare")} value={comparison} onChange={event => go(period, event.target.value as Comparison)}>
          {possible(period).map(one => <option key={one} value={one}>{t(`reports.compare.${one}`)}</option>)}
        </select>
      </div>
      <div className="report-title">
        <h1>{reportTitle(name)}</h1>
        {!back && actions}
      </div>
      <p className="on-paper">{database()?.isTest && <strong>{t("environment.notice")} </strong>}{site.businessName}, {site.siteName} · <bdi>{dayText(from)}</bdi>{from !== to && <> – <bdi>{dayText(to)}</bdi></>}</p>
      {table && !hasRows && <p className="empty">{t("reports.empty")}</p>}
      {table && hasRows && (
        <>
          <Lead name={name} table={table} before={before} previous={previous} isOver={to < today} />
          <DayChart name={name} table={table} before={before} period={period} previous={previous} />
          {isPrinting ? <PaperTable table={table} /> : <ReportTable key={name} name={name} table={table} before={before} isOver={to < today} />}
        </>
      )}
    </section>
  );
}

/** Paper has every row and column, whatever the screen hides. */
function usePrinting(): boolean {
  const [isPrinting, setPrinting] = useState(false);
  useEffect(() => {
    // The browser draws the paper right after it said so.
    const [start, end] = [true, false].map(is => () => flushSync(() => setPrinting(is)));
    addEventListener("beforeprint", start!);
    addEventListener("afterprint", end!);
    return () => { removeEventListener("beforeprint", start!); removeEventListener("afterprint", end!); };
  }, []);
  return isPrinting;
}

const Custom = "custom";

function PeriodChoice({ period, today, onChange }: { period: Period; today: string; onChange: (period: Period) => void }) {
  const usual = usualPeriods(today);
  const found = usual.find(([, one]) => isSame(one, period));
  const [isCustom, setCustom] = useState(false);
  const hasDays = isCustom || !found;

  // Half a date is no date yet, and a period cannot end before it begins.
  const change = (next: Period) => { if (next.from && next.to) onChange(next.from <= next.to ? next : { from: next.to, to: next.from }); };
  const choose = (value: string) => {
    setCustom(value === Custom);
    const chosen = usual.find(([word]) => word === value);
    if (chosen) onChange(chosen[1]);
  };
  return (
    <>
      <select className="period" aria-label={t("reports.period")} value={hasDays ? Custom : found[0]} onChange={event => choose(event.target.value)}>
        {usual.map(([word]) => <option key={word} value={word}>{t(word)}</option>)}
        <option value={Custom}>{t("reports.custom")}</option>
      </select>
      {hasDays && (
        <>
          <input key={`from ${period.from}`} type="date" aria-label={t("reports.from")} defaultValue={period.from} onChange={event => change({ ...period, from: event.target.value })} />
          <input key={`to ${period.to}`} type="date" aria-label={t("reports.to")} defaultValue={period.to} onChange={event => change({ ...period, to: event.target.value })} />
        </>
      )}
    </>
  );
}

// What people look for next. The table says the same in its last row.
const besides = ["Total", "Net", "Tax", "Quantity", "Bills", "Cost"];
const MostBeside = 3;

const span = ({ from, to }: Period) => from === to ? isolate(dayText(from)) : `${isolate(dayText(from))} – ${isolate(dayText(to))}`;

interface LeadProps { name: string; table: Table; before: Table | null; previous: Period | null; isOver: boolean }

function Lead({ name, table, before, previous, isOver }: LeadProps) {
  const lead = leadOf(name, table);
  if (!lead) return null;
  const columns = columnsOf(table);
  const others = besides.map(one => columns.find(c => c.name === one && isSummed(c))).filter((c): c is Placed => c !== undefined && c.name !== lead.name).slice(0, MostBeside);
  const [now, then] = [sumOf(table.rows, lead), before && before.rows.length > 0 ? sumOf(before.rows, lead) : null];
  return (
    <div className="report-lead">
      <p>{columnTitle(lead)}</p>
      <p className="lead">{sumText(table.rows, lead)}</p>
      {previous && (then === null ? <p>{t("reports.nothing-before", { days: span(previous) })}</p> : (
        <p><Change change={changeOf(now, then)} column={lead} isOver={isOver} /> {t("reports.before", { amount: isolate(sumText(before!.rows, lead)), days: span(previous) })}{!isOver && <> {t("reports.not-over")}</>}</p>
      ))}
      {others.length > 0 && <dl className="figures">{others.map(c => <div key={c.name}><dt>{columnTitle(c)}</dt><dd>{sumText(table.rows, c)}</dd></div>)}</dl>}
    </div>
  );
}

// More bars than this are too thin to touch.
const MostDays = 92;

interface DayChartProps { name: string; table: Table; before: Table | null; period: Period; previous: Period | null }

// Only for reports about days, not about the persons or the methods of payment of each day.
function DayChart({ name, table, before, period, previous }: DayChartProps) {
  const lead = leadOf(name, table);
  const columns = columnsOf(table);
  if (lead?.kind !== "Money" || !columns.some(c => c.kind === "Date") || columns.some(c => c.kind !== "Date" && !isNumber(c))) return null;
  const [now, then] = [byDay(table, lead), before && before.rows.length > 0 ? byDay(before, lead) : null];

  // Days without sales are shown too, as nothing.
  const bars: Bar[] = [];
  for (let date = period.from; date <= period.to; date = addDays(date, 1)) {
    if (bars.length === MostDays) return null;
    const text = dayText(date);
    const past = then && previous ? { before: then.get(addDays(previous.from, bars.length)) ?? 0 } : {};
    bars.push({ key: date, name: text, short: <>{text.slice(0, 2)}<span>{text.slice(2, 5)}</span></>, amount: now.get(date) ?? 0, ...past });
  }

  const legend = then && previous && <p className="legend"><span><i />{span(period)}</span><span><s />{span(previous)}</span></p>;
  return <BarChart title={t("reports.each-day", { name: columnTitle(lead) })} bars={bars} legend={legend} />;
}

function byDay(table: Table, amount: Placed): Map<string, number> {
  const day = columnsOf(table).find(c => c.kind === "Date")!;
  const days = new Map<string, number>();
  for (const row of table.rows) days.set(String(row[day.place]), (days.get(String(row[day.place])) ?? 0) + (toPaisa(String(row[amount.place])) ?? 0));
  return days;
}

function PaperTable({ table }: { table: Table }) {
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
