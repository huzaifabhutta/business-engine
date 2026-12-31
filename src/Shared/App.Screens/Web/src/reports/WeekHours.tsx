// When customers come: a week with one field for every two hours. The darker it is, the more orders there are.

import type { ReactNode } from "react";
import { t, type Word } from "../shared/words";
import { columnNamed, sumOf, type Table } from "./table";

const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"] as const;
const Shades = 6;

// What is sold after midnight belongs to the evening before.
const NewDayFrom = 6;
const placeOf = (hour: number) => (hour < NewDayFrom ? hour + 24 : hour) >> 1;

interface WeekHoursProps {
  table: Table;
  weeks: number;
  address: string;

  /** What stands out in it, as entries of a list. */
  children: ReactNode;
}

export function WeekHours({ table, weeks, address, children }: WeekHoursProps) {
  const [weekday, hour, bills] = ["Weekday", "Hour", "Bills"].map(column => columnNamed(table, column));
  const orders = new Map<string, number>();
  for (const row of table.rows) {
    const key = `${row[weekday!.place]} ${placeOf(Number.parseInt(String(row[hour!.place]), 10))}`;
    orders.set(key, (orders.get(key) ?? 0) + sumOf([row], bills!) / 1000 / weeks);
  }

  const places = [...orders.keys()].map(key => Number(key.split(" ")[1]));
  const first = Math.min(...places);
  const columns = Array.from({ length: Math.max(...places) - first + 1 }, (_, i) => first + i);
  const most = Math.max(1, ...orders.values());
  return (
    <section className="insight">
      <h2>{t("findings.week")} <a href={address}>{t("dashboard.report")}</a></h2>
      <p className="hint">{t("findings.week.detail")}</p>
      <table className="week-hours">
        <thead><tr><td />{columns.map(place => <th key={place} scope="col"><bdi>{String(place * 2 % 24).padStart(2, "0")}<span>:00</span></bdi></th>)}</tr></thead>
        <tbody>
          {weekdays.map(day => (
            <tr key={day}>
              <th scope="row">{t(`weekday-short.${day}` as Word)}</th>
              {columns.map(place => {
                const average = Math.round(orders.get(`${day} ${place}`) ?? 0);
                return <td key={place} className={`shade-${Math.min(Shades, Math.ceil(average / most * Shades))}`}>{average}</td>;
              })}
            </tr>
          ))}
        </tbody>
      </table>
      <ul className="week-notes">{children}</ul>
    </section>
  );
}
