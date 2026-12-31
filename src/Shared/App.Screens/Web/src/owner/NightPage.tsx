// What an owner wants to know in the evening: how much came in, is cash missing, and can I believe these figures?

import type { ReactNode } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { addDays } from "../../../Pages/shared/parts.js";
import { useChanges } from "../shared/changes";
import { dateAndTime } from "../shared/text";
import type { Word } from "../shared/words";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask, t } from "./connection";
import { LastWeek } from "./LastWeek";

export type SiteNight = Answer<"ReadNight">["sites"][number];
type MissingMoney = Answer<"ReadMissingMoney">[number];

export interface NightPageProps {
  /** Null for today. */
  day: string | null;

  /** The branches that this person can open. */
  sites: { siteId: string }[];
  goTo: (siteId: string, hash: string) => void;

  /** The reports of this kind of business that say more than those of the engine. */
  instead?: Record<string, string>;
}

const paisa = (amount: string): number => toPaisa(amount) ?? 0;
const go = (day: string) => { location.hash = `#/night/${day}`; };

export function NightPage({ day, sites, goTo, instead }: NightPageProps) {
  const [night, readAgain] = useAnswer(() => ask("ReadNight", { date: day }));

  // Comparing a month of payments takes longer than the figures of one day, so it comes afterwards.
  const [missing, readMissing] = useAnswer(async () => night ? ask("ReadMissingMoney", { date: night.date }) : [], undefined, { about: night?.date });
  useChanges(() => Promise.all([readAgain(), readMissing()]));
  const step = (by: number, sign: string, words: string) => <button type="button" className="round" aria-label={words} onClick={() => { if (night) go(addDays(night.date, by)); }}>{sign}</button>;
  return (
    <>
      <div className="day-choice">
        {step(-1, "‹", t("night.before"))}
        <input key={night?.date} type="date" aria-label={t("bills.day")} defaultValue={night?.date} onChange={event => { if (event.target.value) go(event.target.value); }} />
        {step(1, "›", t("night.after"))}
      </div>
      <div className="nights">
        {night && night.sites.length > 1 && <Together all={night.sites} />}
        {night?.sites.map(site => {
          const isMine = sites.some(one => one.siteId === site.siteId);
          return (
            <Night key={site.siteId} site={site}>
              <Missing all={missing?.filter(one => one.siteId === site.siteId) ?? []} date={night.date} />
              <Exceptions site={site} />
              {isMine && <button type="button" onClick={() => goTo(site.siteId, `#/reports/SalesSummary/${night.date}/${night.date}`)}>{t("night.reports")}</button>}
              {/* Nothing can be said about a site that never sent anything, and its card says so already. */}
              {day === null && isMine && site.lastHeardAt !== null && <LastWeek site={site} instead={instead} open={hash => goTo(site.siteId, hash)} />}
            </Night>
          );
        })}
      </div>
    </>
  );
}

function Together({ all }: { all: SiteNight[] }) {
  const open = all.filter(site => !site.isComplete).length;
  return (
    <article className={open > 0 ? "night" : "night final"}>
      <div className="night-head"><h2>{t("night.together")}</h2><span className="badge">{open > 0 ? t("night.not-final", { count: open }) : t("night:Complete")}</span></div>
      <strong className="night-total">{rupees(all.reduce((sum, site) => sum + paisa(site.total), 0))}</strong>
      <dl><dt>{t("column.Bills")}</dt><dd>{all.reduce((sum, site) => sum + site.bills, 0)}</dd></dl>
    </article>
  );
}

function Night({ site, children }: { site: SiteNight; children: ReactNode }) {
  const difference = site.difference === null ? null : paisa(site.difference);
  const line = (name: string, value: ReactNode, className?: string) => <><dt>{name}</dt><dd className={className}>{value}</dd></>;
  const unlessZero = (name: string, amount: string) => paisa(amount) !== 0 && line(name, rupees(paisa(amount)));
  return (
    <article className={site.isComplete ? "night final" : "night"}>
      <div className="night-head"><h2>{site.name}</h2><span className="badge">{t(`night:${site.state}`)}</span></div>
      {site.state !== "Complete" && (
        <p className="warning">{t(`night:${site.state}-explain`)}{site.lastHeardAt && <small>{t("night.heard")} <bdi>{dateAndTime(site.lastHeardAt)}</bdi></small>}</p>
      )}
      <strong className="night-total">{rupees(paisa(site.total))}</strong>
      <dl>
        {line(t("column.Bills"), site.bills)}
        {site.payments.map(({ method, amount }) => <PaidWith key={method} name={t(`method.${method}` as Word)} amount={amount} />)}
        {unlessZero(t("column.Tax"), site.tax)}{unlessZero(t("column.Discount"), site.discount)}{unlessZero(t("column.Returns"), site.returns)}{unlessZero(t("column.PaidOut"), site.paidOut)}
        {site.expected !== null && line(t("night.expected"), rupees(paisa(site.expected)))}
        {site.counted !== null && line(t("night.counted"), rupees(paisa(site.counted)))}
        {difference !== null && line(t("column.Difference"), differenceText(difference), difference < 0 ? "missing" : undefined)}
      </dl>
      {children}
    </article>
  );
}

const PaidWith = ({ name, amount }: { name: string; amount: string }) => <><dt>{name}</dt><dd>{rupees(paisa(amount))}</dd></>;

function differenceText(difference: number): string {
  if (difference === 0) return t("cash.exact");
  return t(difference < 0 ? "cash.missing" : "cash.too-much", { amount: rupees(Math.abs(difference)) });
}

function Missing({ all, date }: { all: MissingMoney[]; date: string }) {
  return all.length > 0 && (
    <div className="missing-money">
      {all.map(({ method, from, payments, amount }) => (
        <a key={method} className="warning" href={`#/money/${method}/${from}/${date}/Missing`}>{t("night.missing", { method: t(`method.${method}`), count: payments })} <b>{rupees(paisa(amount))}</b></a>
      ))}
    </div>
  );
}

function Exceptions({ site }: { site: SiteNight }) {
  return site.exceptions.length > 0 && (
    <>
      <h3>{t("night.notice")}</h3>
      <ul className="plain">
        {site.exceptions.map(({ person, kind, count, approver, amount }) => (
          <li key={`${person} ${kind} ${approver}`}>
            <span><bdi>{person}</bdi> · {t(`exception.${kind}` as Word)}{count > 1 && <> <bdi dir="ltr">× {count}</bdi></>}{approver && <>, {t("night.approved-by", { name: approver })}</>}</span>
            {paisa(amount) !== 0 && <b>{rupees(paisa(amount))}</b>}
          </li>
        ))}
      </ul>
    </>
  );
}
