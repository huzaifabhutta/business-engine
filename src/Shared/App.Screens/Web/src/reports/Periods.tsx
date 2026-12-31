// Which days a page is about.

import { addDays } from "../../../Pages/shared/parts.js";
import { t, type Word } from "../shared/words";

export interface Period { from: string; to: string }

interface PeriodsProps { period: Period; today: string; onChange: (period: Period) => void; children?: React.ReactNode }

/** The usual periods, and any other one. "children" are more ways to choose. */
export function Periods({ period, today, onChange, children }: PeriodsProps) {
  const yesterday = addDays(today, -1);
  const periods: [Word, Period][] = [
    ["reports.today", { from: today, to: today }], ["reports.yesterday", { from: yesterday, to: yesterday }],
    ["reports.week", { from: addDays(today, -6), to: today }], ["reports.month", { from: `${today.slice(0, 8)}01`, to: today }],
  ];

  // Half a date is no date yet.
  const change = (next: Period) => { if (next.from && next.to) onChange(next); };
  return (
    <div className="filters">
      <div className="groups">
        {periods.map(([word, one]) => (
          <button key={word} type="button" aria-pressed={one.from === period.from && one.to === period.to} onClick={() => onChange(one)}>{t(word)}</button>
        ))}
      </div>
      <input type="date" aria-label={t("reports.from")} defaultValue={period.from} onChange={event => change({ ...period, from: event.target.value })} />
      <input type="date" aria-label={t("reports.to")} defaultValue={period.to} onChange={event => change({ ...period, to: event.target.value })} />
      {children}
    </div>
  );
}
