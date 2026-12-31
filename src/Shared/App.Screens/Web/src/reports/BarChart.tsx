// One bar for each day or hour. The table of the report says the same, so whoever cannot see it misses nothing.

import { type KeyboardEvent, type ReactNode, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";

export interface Bar {
  key: string;

  /** What the chosen bar is called. */
  name: string;

  /** What stands below it, if there is room. */
  short: ReactNode;

  /** In paisa. */
  amount: number;

  /** What it is compared with. It is shown as a line across the bar. */
  before?: number;
}

interface BarChartProps {
  title: string;
  bars: Bar[];
  legend?: ReactNode;
  explain?: (bar: Bar) => ReactNode;
}

const MostWords = 12;

export function BarChart({ title, bars, legend, explain }: BarChartProps) {
  const [chosen, choose] = useState<string | null>(null);
  const all = bars.flatMap(b => [b.amount, b.before ?? 0]);
  const [low, high] = [Math.min(0, ...all), Math.max(0, ...all)];
  if (bars.length < 2 || low === high) return null;

  const step = stepFor(high - low);
  const [bottom, top] = [Math.floor(low / step) * step, Math.ceil(high / step) * step];
  const part = (amount: number) => `${amount / (top - bottom) * 100}%`;
  const lines = Array.from({ length: Math.round((top - bottom) / step) + 1 }, (_, i) => bottom + i * step);
  const best = bars.reduce((most, one) => one.amount > most.amount ? one : most);
  const at = Math.max(0, bars.findIndex(b => b.key === (chosen ?? best.key)));
  const now = bars[at]!;
  const each = Math.ceil(bars.length / MostWords);
  const move = (event: KeyboardEvent) => {
    const by = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
    if (!by) return;
    event.preventDefault();
    choose(bars[Math.min(bars.length - 1, Math.max(0, at + by))]!.key);
  };
  return (
    <figure className="chart">
      <figcaption>
        <strong>{title}</strong>
        <output><b>{rupees(now.amount)}</b><bdi>{now.name}</bdi>{explain?.(now)}</output>
        {legend}
      </figcaption>
      <div className="plot" dir="ltr" tabIndex={0} role="group" aria-label={title} onKeyDown={move}>
        <div className="area">
          {lines.map(amount => <div key={amount} className={amount === 0 ? "line zero" : "line"} style={{ bottom: part(amount - bottom) }}><span>{rupees(amount)}</span></div>)}
          <div className="days">
            {bars.map((bar, i) => (
              <div key={bar.key} className={i === at ? "day chosen" : "day"} onClick={() => choose(bar.key)} onPointerEnter={event => { if (event.pointerType === "mouse") choose(bar.key); }}>
                <i className={bar.amount < 0 ? "below" : undefined} style={{ height: part(Math.abs(bar.amount)), bottom: part(Math.min(0, bar.amount) - bottom) }} />
                {bar.before !== undefined && <s style={{ bottom: part(bar.before - bottom) }} />}
                {i % each === 0 && <small>{bar.short}</small>}
              </div>
            ))}
          </div>
        </div>
      </div>
    </figure>
  );
}

// Round numbers, and at most five lines.
function stepFor(range: number): number {
  const unit = 10 ** Math.floor(Math.log10(range));
  return [.25, .5, 1, 2, 2.5, 5, 10].map(times => Math.max(100, Math.round(times * unit))).find(step => range / step <= 4) ?? range;
}
