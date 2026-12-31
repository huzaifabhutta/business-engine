// How the day goes, compared with the same weekday until the same time. Every figure opens the report that it comes from.

import type { ReactNode } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import * as api from "../../../Pages/shared/api.js";
import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import { addDays } from "../../../Pages/shared/parts.js";
import { Blocks, EditBar, EditButton } from "../blocks/Blocks";
import { type Part, useLayout } from "../blocks/layout";
import type { Guide } from "../reports";
import { type Bar, BarChart } from "../reports/BarChart";
import { insightBlocks, insightParts, readInsights } from "../reports/insights";
import { addressOf } from "../reports/ReportsPage";
import { cellText, columnNamed, columnTitle, sumOf, type Table, type Value } from "../reports/table";
import { useChanges } from "../shared/changes";
import { type Answer, ask, may, type Site } from "../shared/engine";
import { dayText, weekdayOf } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { Attention } from "./Attention";

type Day = Answer<"ReadDashboard">;

// Time goes on, also while nobody sells.
const EveryMinute = 60_000;
const MostItems = 6;

interface DashboardPageProps { site: Site; guide: Guide; date: string | null }

export function DashboardPage({ site, guide, date }: DashboardPageProps) {
  const [known, readAgain] = useAnswer(() => readAll(guide, date), EveryMinute);
  useChanges(change => change === null || /^(sale|invoice|day|cash)\./.test(change) || guide.live?.concerns(change) ? readAgain() : null);
  const layout = useLayout("dashboard", partsOf(guide));

  // They look at whole weeks, so nobody waits for them who did not add one.
  const hasInsights = layout?.places.some(place => !place.isHidden && insightParts(guide).some(part => part.name === place.name)) ?? false;
  const [insights] = useAnswer(async () => hasInsights ? await readInsights(guide, InsightWeeks, null) : null, undefined, { about: String(hasInsights) });
  if (!known || !layout) return null;
  const { day, items, profits, payments, cash } = known;
  const report = (name: string) => addressOf(name, day.date, day.date);
  return (
    <>
      <EditBar layout={layout} />
      <div className="dashboard-head">
        <h1>{t("dashboard")}</h1>
        <DayChoice day={day} isChosen={date !== null} />
        <EditButton layout={layout} />
      </div>
      <Blocks layout={layout} contents={{
        figures: <Figures day={day} address={report} />,
        now: date === null && <Live guide={guide} cash={cash} address={report("DailyClosing")} />,
        hours: <section className="panel"><Hours day={day} /></section>,
        attention: <Attention site={site} guide={guide} date={day.date} />,
        items: <Items table={items} profits={profits} itemReport={report(itemReport(guide))} profitReport={report(guide.profitReport?.name ?? "")} />,
        payments: <Payments table={payments} address={report("Payments")} />,
        ...insights && withPeriod(insightBlocks(insights, InsightWeeks, guide)),
      }} />
    </>
  );
}

const InsightWeeks = 4;

// Everything else on this page is about one day.
const withPeriod = (blocks: Record<string, ReactNode>) =>
  Object.fromEntries(Object.entries(blocks).map(([name, block]) => [name, block && <><p className="block-period">{t("findings.last-weeks")}</p>{block}</>]));

const partsOf = (guide: Guide): Part[] => [
  { name: "figures", title: t("dashboard.figures"), width: 6 }, { name: "now", title: t("dashboard.now"), width: 6 },
  { name: "hours", title: t("dashboard.hours"), width: 4 }, { name: "attention", title: t("attention"), width: 2 },
  { name: "items", title: t("dashboard.items"), width: 4 }, { name: "payments", title: t("dashboard.payments"), width: 2 },
  ...insightParts(guide).map(part => ({ ...part, isExtra: true })),
];

const itemReport = (guide: Guide) => guide.insteadOf?.SalesByItem ?? "SalesByItem";

async function readAll(guide: Guide, date: string | null) {
  const day = await ask("ReadDashboard", { date });
  const run = (name: string) => ask("RunReport", { name, siteIds: [api.device().siteId], from: day.date, to: day.date });

  // The engine refuses it to whoever may not see what an item earns.
  const profit = guide.profitReport;
  const [items, profits, payments, cash] = await Promise.all([
    run(itemReport(guide)), profit && may(profit.needs) ? run(profit.name) : null, run("Payments"), run("DailyClosing"), date === null ? guide.live?.read() : null,
  ]);
  return { day, items, profits, payments, cash };
}

function DayChoice({ day, isChosen }: { day: Day; isChosen: boolean }) {
  const go = (to: string) => { location.hash = `#/dashboard/${to}`; };
  return (
    <div className="day-choice">
      <button type="button" className="round" aria-label={t("dashboard.before")} onClick={() => go(addDays(day.date, -1))}>‹</button>
      <input key={day.date} type="date" aria-label={t("dashboard.day")} defaultValue={day.date} onChange={event => { if (event.target.value) go(event.target.value); }} />
      <button type="button" className="round" aria-label={t("dashboard.after")} onClick={() => go(addDays(day.date, 1))}>›</button>
      {isChosen && <button type="button" onClick={() => { location.hash = "#/dashboard"; }}>{t("reports.today")}</button>}
    </div>
  );
}

const paisa = (amount: string) => toPaisa(amount) ?? 0;

function Figures({ day, address }: { day: Day; address: (report: string) => string }) {
  const { now, before } = day;
  const weekday = weekdayOf(day.date);

  // In whole rupees, because nobody counts an average.
  const average = ({ net, bills }: Day["now"]) => bills > 0 ? Math.round(paisa(net) / bills / 100) * 100 : null;
  const compared = (text: (before: Day["now"]) => string | null) => {
    const value = before && text(before);
    return value ? t("dashboard.compared", { weekday, value }) : t("dashboard.nothing-before", { weekday });
  };
  const money = (amount: number | null) => amount === null ? null : rupees(amount);

  // As the clock of the site says it. Whoever looks from elsewhere can have another one.
  const time = day.until?.slice(11, 16);
  return (
    <div className="key-figures">
      <Figure address={address("SalesByHour")} name={time ? t("dashboard.net-until", { time }) : t("column.Net")} value={rupees(paisa(now.net))}
        note={compared(b => rupees(paisa(b.net)))} change={before && paisa(before.net) > 0 ? (paisa(now.net) - paisa(before.net)) / paisa(before.net) : null} />
      <Figure address={address("SalesSummary")} name={t("column.Bills")} value={String(now.bills)} note={compared(b => String(b.bills))} />
      <Figure address={address("SalesSummary")} name={t("dashboard.average")} value={money(average(now)) ?? "–"} note={compared(b => money(average(b)))} />
      <Figure address={address("SalesSummary")} name={t("dashboard.discounts")} value={rupees(paisa(now.discount))}
        note={t("dashboard.returns", { amount: rupees(-paisa(now.returns)) })} />
    </div>
  );
}

interface FigureProps { address: string; name: string; value: string; note: string; change?: number | null }

function Figure({ address, name, value, note, change }: FigureProps) {
  return (
    <a href={address}>
      <span>{name}</span><b>{value}</b>
      <small>{change !== undefined && change !== null && <><bdi className={change < 0 ? "down" : "up"}>{change < 0 ? "−" : "+"}{(Math.abs(change) * 100).toFixed(1)}%</bdi> · </>}{note}</small>
    </a>
  );
}

/** What can only be said about this moment. */
function Live({ guide, cash, address }: { guide: Guide; cash: Table; address: string }) {
  const [expected, counted] = [columnNamed(cash, "Expected"), columnNamed(cash, "Counted")];
  const held = cash.rows.filter(row => (row[counted.place] ?? null) === null);
  const tiles = guide.live?.tiles() ?? [];
  const inside = ({ value, isLate, name }: { value: ReactNode; isLate?: boolean; name: string }) => <><b className={isLate ? "late" : undefined}>{value}</b><span>{name}</span></>;
  return (
    <div className="live-figures">
      {tiles.map(tile => mayOpen(tile.page)
        ? <button key={tile.name} type="button" onClick={() => goTo(tile.page)}>{inside(tile)}</button>
        : <div key={tile.name}>{inside(tile)}</div>)}
      <a href={address}>{inside({ name: t("dashboard.cash"), value: rupees(sumOf(held, expected)) })}</a>
    </div>
  );
}

function Hours({ day }: { day: Day }) {
  const clock = (hour: number) => `${String(hour % 24).padStart(2, "0")}:00`;
  const bars: Bar[] = day.hours.map(({ hour, net, before }) => ({
    key: String(hour), name: `${clock(hour)} – ${clock(hour + 1)}`, short: String(hour).padStart(2, "0"), amount: paisa(net), before: paisa(before),
  }));
  const weekday = weekdayOf(day.date);
  const hasBefore = bars.some(b => b.before !== 0);
  if (!bars.some(b => b.amount !== 0 || b.before !== 0)) return <><h2>{t("dashboard.hours")}</h2><p className="empty">{t("reports.empty")}</p></>;
  const legend = hasBefore && <p className="legend"><span><i />{dayText(day.date)}</span><span><s />{dayText(day.comparedWith)}</span></p>;
  return (
    <>
      <BarChart title={t("dashboard.hours")} bars={bars} legend={legend} explain={bar => hasBefore && <small>{t("dashboard.compared", { weekday, value: rupees(bar.before ?? 0) })}</small>} />
      {bars.length === 1 && <><h2>{t("dashboard.hours")}</h2><p><bdi>{bars[0]!.name}</bdi> <b>{rupees(bars[0]!.amount)}</b></p></>}
    </>
  );
}

/** Without the items whose cost nobody has entered. */
function profitsByItem(table: Table): Map<Value | undefined, Value> {
  const [item, profit] = [columnNamed(table, "Item"), columnNamed(table, "Profit")];
  return new Map(table.rows.flatMap(row => row[profit.place] ? [[row[item.place], row[profit.place] ?? null] as const] : []));
}

interface ItemsProps { table: Table; profits: Table | null; itemReport: string; profitReport: string }

function Items({ table, profits, itemReport, profitReport }: ItemsProps) {
  const [item, quantity, net] = [columnNamed(table, "Item"), columnNamed(table, "Quantity"), columnNamed(table, "Net")];
  const first = table.rows.toSorted((a, b) => sumOf([b], net) - sumOf([a], net)).slice(0, MostItems);

  // If no item has a cost, the column would say nothing.
  const profit = profits && columnNamed(profits, "Profit");
  const earned = profits ? profitsByItem(profits) : new Map();
  const hasProfit = earned.size > 0;
  return (
    <section className="panel">
      <h2>{t("dashboard.items")} <a href={hasProfit ? profitReport : itemReport}>{t("dashboard.report")}</a></h2>
      {first.length === 0 ? <p className="empty">{t("reports.empty")}</p> : (
        <div className="report">
          <table>
            <thead><tr><th scope="col">{columnTitle(item)}</th>{[quantity, net, ...(profit && hasProfit ? [profit] : [])].map(c => <th key={c.name} scope="col" className="number">{columnTitle(c)}</th>)}</tr></thead>
            <tbody>
              {first.map((row, i) => (
                <tr key={i}>
                  <td className="name"><bdi>{cellText(row[item.place] ?? null, item)}</bdi></td>
                  <td className="number">{cellText(row[quantity.place] ?? null, quantity)}</td>
                  <td className="number">{cellText(row[net.place] ?? null, net)}</td>
                  {profit && hasProfit && <td className="number">{cellText(earned.get(row[item.place]) ?? null, profit)}</td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

function Payments({ table, address }: { table: Table; address: string }) {
  const [method, total] = [columnNamed(table, "PaymentMethod"), columnNamed(table, "Total")];
  const all = table.rows.map(row => ({ name: cellText(row[method.place] ?? null, method), amount: sumOf([row], total) })).toSorted((a, b) => b.amount - a.amount);
  const most = Math.max(1, ...all.map(p => p.amount));
  return (
    <section className="panel">
      <h2>{t("dashboard.payments")} <a href={address}>{t("dashboard.report")}</a></h2>
      {all.length === 0 ? <p className="empty">{t("reports.empty")}</p> : (
        <>
          <p>{t("dashboard.with-tax", { amount: rupees(sumOf(table.rows, total)) })}</p>
          <dl className="shares">{all.map(({ name, amount }) => <div key={name}><dt>{name}</dt><dd><i style={{ width: `${Math.max(0, amount) / most * 100}%` }} /></dd><dd><b>{rupees(amount)}</b></dd></div>)}</dl>
        </>
      )}
    </section>
  );
}
