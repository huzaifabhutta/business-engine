// How a day goes at each branch, beside the same weekday before. Every figure is as old as the last contact with its branch.

import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { addDays } from "../../../Pages/shared/parts.js";
import { useChanges } from "../shared/changes";
import { dateAndTime, weekdayOf } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask, t } from "./connection";

type Day = Answer<"CompareSites">[number];

interface BranchesPageProps {
  /** Null for today. */
  date: string | null;
  goTo: (siteId: string, hash: string) => void;
}

const paisa = (amount: string): number => toPaisa(amount) ?? 0;
const go = (date: string) => { location.hash = `#/branches/${date}`; };
const EveryMinute = 60_000;

export function BranchesPage({ date, goTo }: BranchesPageProps) {
  const [all, readAgain] = useAnswer(() => ask("CompareSites", { date }), EveryMinute);
  useChanges(readAgain);
  const first = all?.[0];
  if (!first) return null;
  const now = first.day.date;
  const [net, before] = [all.reduce((sum, s) => sum + paisa(s.day.now.net), 0), all.reduce((sum, s) => sum + paisa(s.day.before?.net ?? "0"), 0)];
  return (
    <>
      <div className="day-choice">
        <button type="button" className="round" aria-label={t("night.before")} onClick={() => go(addDays(now, -1))}>‹</button>
        <input key={now} type="date" aria-label={t("bills.day")} defaultValue={now} onChange={event => { if (event.target.value) go(event.target.value); }} />
        <button type="button" className="round" aria-label={t("night.after")} onClick={() => go(addDays(now, 1))}>›</button>
      </div>
      <section className="branches">
        <h2>{t("branches.together")}</h2>
        <p>{t("column.Net")}</p>
        <strong className="branches-total">{rupees(net)}</strong>
        <p><Change now={net} before={before} /> <Before amount={before} date={now} /></p>
        <ul>{all.map(site => <li key={site.siteId}><Branch site={site} open={() => goTo(site.siteId, date ? `#/dashboard/${now}` : "#/dashboard")} /></li>)}</ul>
      </section>
    </>
  );
}

function Branch({ site: { name, state, lastHeardAt, day: { date, now, before } }, open }: { site: Day; open: () => void }) {
  const average = now.bills > 0 ? Math.round(paisa(now.net) / now.bills / 100) * 100 : null;
  return (
    <button type="button" onClick={open}>
      <strong><bdi>{name}</bdi></strong><b>{rupees(paisa(now.net))}</b>
      <span>{t("column.Bills")} {now.bills}</span><Change now={paisa(now.net)} before={paisa(before?.net ?? "0")} />
      {average !== null && <small>{t("dashboard.average")} {rupees(average)}</small>}
      <small><Before amount={paisa(before?.net ?? "0")} date={date} /></small>
      <small>{t(`night:${state}`)}{lastHeardAt && <> · {t("night.heard")} <bdi>{dateAndTime(lastHeardAt)}</bdi></>}</small>
    </button>
  );
}

function Change({ now, before }: { now: number; before: number }) {
  if (before <= 0) return null;
  const change = (now - before) / before;
  return <bdi dir="ltr" className={change < 0 ? "down" : "up"}>{change < 0 ? "−" : "+"}{(Math.abs(change) * 100).toFixed(1)}%</bdi>;
}

/** The same weekday before, until the same time. */
const Before = ({ amount, date }: { amount: number; date: string }) => amount > 0 && <>{t("dashboard.compared", { weekday: weekdayOf(date), value: rupees(amount) })}</>;
