// The rows of a report. A reader sorts, groups and searches them, and hides columns. The last row is always about the whole report.

import { type ReactNode, useRef, useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { useMedia } from "../shared/useMedia";
import { t } from "../shared/words";
import { type Column, cellText, columnsOf, columnTitle, isNumber, isSummed, leadOf, type Placed, sumOf, sumText, type Table, type Value } from "./table";

type Rows = Table["rows"];

/** One line of the table: a row, or a group of them with their sums. */
interface Line { key: string; title: string; rows: Rows; now: number; before: number | null }
interface Group extends Line { lines: Line[] }
interface Order { by: string; isDown: boolean }

const ByChange = "change";

// The figures above say them already.
const usuallyHidden: Record<string, string[]> = { Net: ["OnBills", "Sales", "Tax", "Total"], Profit: ["Net", "Cost"] };

// A phone has room for the figure that matters most only without these.
const hiddenOnPhones = ["Returns", "Discount"];

// So many rows are open at first. More are one press away.
const RowsAtFirst = 12;
const WorthSearching = 6;

// More of it is good. Of refunds or of tax nobody can say that.
const welcome = ["Net", "Profit", "Total"];

const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

/** How much more there is, in percent. Null if there was nothing before. */
export const changeOf = (now: number, before: number | null): number | null => before === null || before === 0 ? null : Math.round((now - before) / Math.abs(before) * 100);

interface ChangeProps { change: number | null; column: Column; isOver: boolean }

/** As long as a day goes on, less is no bad sign yet, so it has no colour. */
export function Change({ change, column, isOver }: ChangeProps) {
  if (change === null) return <span>–</span>;
  const look = change !== 0 && isOver && welcome.includes(column.name) ? change > 0 ? "up" : "down" : "steady";
  return <bdi className={look}>{change > 0 ? "+" : change < 0 ? "−" : ""}{Math.abs(change).toLocaleString("en-US")}%</bdi>;
}

interface ReportTableProps { name: string; table: Table; before: Table | null; isOver: boolean }

export function ReportTable({ name, table, before, isOver }: ReportTableProps) {
  const columns = columnsOf(table);
  const lead = leadOf(name, table);

  // Usually these are texts. A report about tax rates has only numbers, and its first one names the row.
  const texts = columns.filter(c => !isNumber(c));
  const names = texts.length > 0 ? texts : columns.slice(0, 1);
  const numbers = columns.filter(c => !names.includes(c));
  const hasDays = names.some(c => c.kind === "Date");
  const groupable = names.length > 1 ? names.filter(c => c.kind !== "Date") : [];

  const isPhone = useMedia("(max-width: 640px)");
  const [hidden, hide] = useHidden(name, [...usuallyHidden[lead?.name ?? ""] ?? [], ...isPhone ? hiddenOnPhones : []].filter(one => numbers.some(c => c.name === one)));
  const [groupedBy, groupBy] = useState(groupable[0] === names[0] ? groupable[0]?.name ?? "" : "");
  const [order, sort] = useState<Order | null>(lead && !hasDays && !names.some(c => c.name === "Hour") ? { by: lead.name, isDown: true } : null);
  const [search, find] = useState("");
  const [turned, turn] = useState<string[]>([]);

  const group = groupable.find(c => c.name === groupedBy);
  const titles = names.filter(c => c !== group);
  const shown = numbers.filter(c => !hidden.includes(c.name));
  const canCompare = before !== null && before.rows.length > 0 && lead !== null && !hasDays;
  const hasShare = lead !== null && !hasDays && table.rows.length > 1;

  const keyOf = (row: Rows[number], of: Placed[]) => JSON.stringify(of.map(c => row[c.place] ?? null));
  const earlier = (of: Placed[]) => sumsBy(canCompare ? before.rows : [], row => keyOf(row, of), lead);
  const [beforeEach, beforeGroup] = [earlier(names), earlier(group ? [group] : [])];
  const amount = (rows: Rows) => lead ? sumOf(rows, lead) : 0;
  const word = search.trim().toLocaleLowerCase();
  const found = word ? table.rows.filter(row => names.some(c => cellText(row[c.place] ?? null, c).toLocaleLowerCase().includes(word))) : table.rows;

  const lines = found.map((row, i): Line => {
    const key = keyOf(row, names);
    return { key: `${key} ${i}`, title: cellText(row[titles[0]!.place] ?? null, titles[0]!), rows: [row], now: amount([row]), before: beforeEach.get(key) ?? null };
  });
  const compare = order && comparerOf(order, columns);
  const inOrder = <T extends Line>(all: T[]): T[] => compare ? all.toSorted(compare) : all;
  const groups = group ? inOrder([...groupedLines(lines, line => keyOf(line.rows[0]!, [group]))].map(([key, inside]): Group => {
    const rows = inside.flatMap(line => line.rows);
    return { key, title: cellText(rows[0]![group.place] ?? null, group), rows, now: amount(rows), before: beforeGroup.get(key) ?? null, lines: inOrder(inside) };
  })) : [];
  const openAtFirst = firstOpen(groups);
  const isOpen = (one: Group) => word !== "" || openAtFirst.includes(one.key) !== turned.includes(one.key);

  // A search shows only some rows of a group, and what all of them sold before says nothing about these.
  const total = Math.max(1, amount(table.rows));
  const most = Math.max(1, ...(group ? groups : lines).map(line => line.now));
  const sortedBy = (by: string, isText = false) => sort(order?.by === by ? { by, isDown: !order.isDown } : { by, isDown: !isText });
  const head = (by: string, title: string, isText: boolean) => (
    <th key={by} scope="col" className={isText ? undefined : "number"} aria-sort={order?.by === by ? order.isDown ? "descending" : "ascending" : undefined}>
      <button type="button" onClick={() => sortedBy(by, isText)}>{title}</button>
    </th>
  );
  const rest = (line: Line, isGroup: boolean) => (
    <>
      {shown.map(c => <td key={c.name} className="number">{isGroup ? isSummed(c) && sumText(line.rows, c) : cellText(line.rows[0]![c.place] ?? null, c)}</td>)}
      {canCompare && <td className="number">{!(isGroup && word) && <Change change={changeOf(line.now, line.before)} column={lead} isOver={isOver} />}</td>}
      {hasShare && <td className="portion"><span>{percentOf(line.now / total)}</span>{line.now > 0 && <i style={{ width: `calc((100% - 3rem) * ${line.now / most})` }} />}</td>}
    </>
  );
  const row = (line: Line) => (
    <tr key={line.key} className={group && "inside"}>
      {titles.map((c, i) => <td key={c.name} className={i === 0 && c.kind !== "Date" ? "name" : undefined}><bdi>{cellText(line.rows[0]![c.place] ?? null, c)}</bdi></td>)}
      {rest(line, false)}
    </tr>
  );
  return (
    <>
      <div className="report-tools">
        {table.rows.length >= WorthSearching && <input type="search" placeholder={t("reports.search-rows")} aria-label={t("reports.search-rows")} value={search} onChange={event => find(event.target.value)} />}
        {groupable.length > 0 && (
          <select aria-label={t("reports.group")} value={group?.name ?? ""} onChange={event => { groupBy(event.target.value); turn([]); }}>
            {groupable.map(c => <option key={c.name} value={c.name}>{t("reports.group-by", { name: columnTitle(c) })}</option>)}
            <option value="">{t("reports.no-groups")}</option>
          </select>
        )}
        {numbers.length > 1 && <ColumnChoice columns={numbers} hidden={hidden} onChange={hide} />}
      </div>
      {lines.length === 0 ? <p className="empty">{t("reports.no-rows")}</p> : (
        <div className="report sortable">
          <table>
            <thead><tr>
              {titles.map(c => head(c.name, columnTitle(c), true))}
              {shown.map(c => head(c.name, columnTitle(c), false))}
              {canCompare && head(ByChange, t("reports.change"), false)}
              {hasShare && <th scope="col" className="portion">{t("reports.share")}</th>}
            </tr></thead>
            {group ? groups.map(one => (
              <tbody key={one.key}>
                <tr className="group">
                  <td colSpan={titles.length}><button type="button" aria-expanded={isOpen(one)} disabled={word !== ""} onClick={() => turn(turned.includes(one.key) ? turned.filter(key => key !== one.key) : [...turned, one.key])}><bdi>{one.title}</bdi></button></td>
                  {rest(one, true)}
                </tr>
                {isOpen(one) && one.lines.map(row)}
              </tbody>
            )) : <tbody>{inOrder(lines).map(row)}</tbody>}
            {table.rows.length > 1 && (
              <tfoot><tr>
                {titles.map((c, i) => <td key={c.name}>{i === 0 && t(word ? "reports.total-of-all" : "pay.total")}</td>)}
                {shown.map(c => <td key={c.name} className="number">{isSummed(c) && sumText(table.rows, c)}</td>)}
                {canCompare && <td />}{hasShare && <td className="portion" />}
              </tr></tfoot>
            )}
          </table>
        </div>
      )}
    </>
  );
}

const percentOf = (part: number) => part > 0 && part < .005 ? "<1%" : `${Math.round(Math.max(0, part) * 100)}%`;

function groupedLines(lines: Line[], keyOf: (line: Line) => string): Map<string, Line[]> {
  const groups = new Map<string, Line[]>();
  for (const line of lines) groups.set(keyOf(line), [...groups.get(keyOf(line)) ?? [], line]);
  return groups;
}

function sumsBy(rows: Rows, keyOf: (row: Rows[number]) => string, column: Placed | null): Map<string, number> {
  const sums = new Map<string, number>();
  if (column) for (const row of rows) sums.set(keyOf(row), (sums.get(keyOf(row)) ?? 0) + sumOf([row], column));
  return sums;
}

/** The first groups, until the screen is full. */
function firstOpen(groups: Group[]): string[] {
  let count = 0;
  return groups.filter(group => (count += group.lines.length) <= RowsAtFirst || count === group.lines.length).map(group => group.key);
}

/** What has no value stands last, whichever way it is sorted. */
function comparerOf({ by, isDown }: Order, columns: Placed[]): (a: Line, b: Line) => number {
  const column = columns.find(c => c.name === by);
  const valueOf = (line: Line): number | string | null => {
    if (!column) return changeOf(line.now, line.before);
    if (isSummed(column)) return sumOf(line.rows, column);
    if ("lines" in line) return isNumber(column) ? null : line.title;
    const value: Value = line.rows[0]![column.place] ?? null;
    if (isNumber(column)) return value === null ? null : Number(value);
    return column.kind === "Date" || column.name === "Hour" ? String(value) : column.name === "Weekday" ? weekdays.indexOf(String(value)) : cellText(value, column);
  };
  return (one, other) => {
    const [a, b] = [valueOf(one), valueOf(other)];
    if (a === null || b === null) return Number(a === null) - Number(b === null);
    return (typeof a === "number" && typeof b === "number" ? a - b : String(a).localeCompare(String(b), undefined, { numeric: true })) * (isDown ? -1 : 1);
  };
}

interface ColumnChoiceProps { columns: Placed[]; hidden: string[]; onChange: (hidden: string[]) => void }

function ColumnChoice({ columns, hidden, onChange }: ColumnChoiceProps) {
  const [isOpen, open] = useState(false);
  const button = useRef<HTMLButtonElement>(null);
  const close = () => { open(false); button.current?.focus(); };
  const count = columns.filter(c => !hidden.includes(c.name)).length;
  const box = (key: string, isOn: boolean, words: ReactNode, change: () => void) => <label key={key}><input type="checkbox" checked={isOn} onChange={change} />{words}</label>;
  return (
    <div className="column-choice" onKeyDown={event => { if (event.key === "Escape" && isOpen) close(); }} onBlur={event => { if (!event.currentTarget.contains(event.relatedTarget)) open(false); }}>
      <button ref={button} type="button" aria-expanded={isOpen} onClick={() => open(!isOpen)}>{t("reports.columns", { shown: count, count: columns.length })}</button>
      {isOpen && (
        <div tabIndex={-1}>
          {columns.map(c => box(c.name, !hidden.includes(c.name), columnTitle(c), () => onChange(hidden.includes(c.name) ? hidden.filter(one => one !== c.name) : [...hidden, c.name])))}
          <button type="button" disabled={count === columns.length} onClick={() => onChange([])}>{t("reports.all-columns")}</button>
        </div>
      )}
    </div>
  );
}

/** Which columns a reader hides, for each report. The device remembers it, like the language. */
function useHidden(report: string, usual: string[]): [hidden: string[], hide: (hidden: string[]) => void] {
  const place = `report-columns:${report}`;
  const [hidden, setHidden] = useState<string[]>(() => api.recall(place) ?? usual);
  return [hidden, next => { setHidden(next); api.keep(place, next); }];
}
