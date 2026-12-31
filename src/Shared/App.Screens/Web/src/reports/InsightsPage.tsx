// How sales went in one sentence, the few changes that matter most, what to do with each item, and when customers come.

import { type ReactNode, useState } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import * as api from "../../../Pages/shared/api.js";
import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import { isAboutPerson, isolate, isSayable, tell } from "../../../Pages/shared/findings.js";
import type { Guide } from "../reports";
import { useChanges } from "../shared/changes";
import { type Answer, ask, may } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { isKnown, t, type Word } from "../shared/words";
import { ItemGroups } from "./ItemGroups";
import { addressOf, subjectOfReport } from "./ReportsPage";
import { WeekHours } from "./WeekHours";

export type List = Answer<"ReadFindings">;
export type Finding = List["findings"][number];

const Hours = "SalesByHour";
const FirstCards = 3;
const lengths = { 4: "findings.four-weeks", 1: "findings.one-week" } as const;

// These stand beside the week that shows them.
const aboutWeek = ["BusiestTime", "QuietDay"];

// What costs money comes before what takes time, and both come before how often something is ordered.
const urgency: Record<string, number> = { Money: 0, Percent: 1, Minutes: 2 };

interface InsightsPageProps { guide: Guide; weeks: keyof typeof lengths; to: string | null }

export function InsightsPage({ guide, weeks, to }: InsightsPageProps) {
  const [known, readAgain] = useAnswer(() => readAll(guide, weeks, to));

  // Sales of today change nothing here. What an owner sees far away can still be arriving.
  useChanges(change => change === null ? readAgain() : null);
  const list = known?.list;
  return (
    <>
      <div className="insights-head">
        <h1>{t("findings")}</h1>
        <div className="groups">
          {([4, 1] as const).map(length => <button key={length} type="button" aria-pressed={length === weeks} onClick={() => { location.hash = `#/findings/${length}`; }}>{t(lengths[length])}</button>)}
        </div>
      </div>
      {list && <Lead list={list} />}
      {list && (known.hours ? <Insights list={list} hours={known.hours} profits={known.profits} weeks={weeks} guide={guide} /> : <TooEarly list={list} />)}
    </>
  );
}

async function readAll(guide: Guide, weeks: number, to: string | null) {
  const list = await ask("ReadFindings", { siteId: api.device().siteId, weeks, to });

  // Before there are enough orders, chance explains nearly everything.
  if (list.bills < list.fewestBills) return { list, hours: null, profits: null };
  const run = (name: string) => ask("RunReport", { name, siteIds: [api.device().siteId], from: list.from, to: list.to });

  // The engine refuses it to whoever may not see what an item earns.
  const profit = guide.profitReport;
  const [hours, profits] = await Promise.all([run(Hours), profit && may(profit.needs) ? run(profit.name) : null]);
  return { list, hours, profits };
}

const paisa = (amount: string) => toPaisa(amount) ?? 0;

function Lead({ list }: { list: List }) {
  const [now, before] = [paisa(list.total), list.earlierTotal === null ? 0 : paisa(list.earlierTotal)];
  const percent = before > 0 ? Math.round((now - before) / before * 100) : null;

  // Only what is more than chance has a colour.
  const total = list.findings.find(f => f.subject === null);
  return (
    <section className="insights-lead">
      <p className="lead">
        {percent === null ? t("findings.total", { amount: isolate(rupees(now)) }) : percent === 0 ? t("findings.same")
          : <Marked word={percent > 0 ? "findings.rose" : "findings.fell"} className={total && (total.tone === "Good" ? "up" : "down")}>{Math.abs(percent)}%</Marked>}
      </p>
      <p>
        {t("findings.detail", { amount: isolate(rupees(now)), bills: list.bills.toLocaleString("en-US"), from: isolate(dayText(list.from)), to: isolate(dayText(list.to)) })}
        {before > 0 && <> {t("findings.before", { amount: isolate(rupees(before)) })}</>}
      </p>
      {!list.isComplete && <p className="warning">{t("findings.not-complete")}</p>}
      {list.comparison !== "Compared" && list.bills >= list.fewestBills && <p className="insights-note">{t(`findings.${list.comparison}`)}</p>}
    </section>
  );
}

/** A sentence whose figure stands out, wherever it stands in this language. */
function Marked({ word, className, children }: { word: Word; className?: string; children: ReactNode }) {
  const [start, end] = t(word, { change: "\n" }).split("\n");
  return <>{start}<bdi className={className}>{children}</bdi>{end}</>;
}

function TooEarly({ list: { bills, fewestBills } }: { list: List }) {
  const words = t("findings.orders-needed", { bills, needed: fewestBills });
  return (
    <section className="insights-early">
      <h2>{t("findings.TooFewSales")}</h2>
      <p>{t("findings.orders-needed.detail")}</p>
      <progress value={bills} max={fewestBills} aria-label={words} />
      <small>{words}</small>
    </section>
  );
}

interface InsightsProps { list: List; hours: Answer<"RunReport">; profits: Answer<"RunReport"> | null; weeks: number; guide: Guide }

function Insights({ list, hours, profits, weeks, guide }: InsightsProps) {
  // What is about everything stands in the first sentence.
  const known = list.findings.filter(f => f.subject !== null && isSayable(f));
  const people = known.filter(isAboutPerson);
  const week = known.filter(f => aboutWeek.includes(f.name));
  return (
    <>
      <Changes all={known.filter(f => !people.includes(f) && !week.includes(f))} list={list} guide={guide} />
      <div className="insights-two">
        {profits && guide.profitReport && <ItemGroups table={profits} report={guide.profitReport} list={list} />}
        <WeekHours table={hours} weeks={weeks} address={addressOf(Hours, list.from, list.to)}>
          {week.map(finding => { const { title, figures } = tell(finding, list); return <li key={finding.name}><b>{title}</b> <span>{figures}</span></li>; })}
        </WeekHours>
      </div>
      {people.length > 0 && <People all={people} list={list} guide={guide} />}
    </>
  );
}

function Changes({ all, list, guide }: { all: Finding[]; list: List; guide: Guide }) {
  const [isOpen, open] = useState(false);
  if (all.length === 0) return <p className="insights-note">{t("findings.nothing")}</p>;
  const sorted = [...firstOfEach(all.filter(f => f.tone === "Bad")), ...firstOfEach(all.filter(f => f.tone === "Notice")), ...firstOfEach(all.filter(f => f.tone === "Good"))];
  const isAllGood = sorted[0]!.tone === "Good";
  return (
    <section>
      <h2>{t(isAllGood ? "findings.Good" : "findings.first")}</h2>
      {!isAllGood && <p className="hint">{t("findings.first.detail")}</p>}
      <div className="cards">
        {(isOpen ? sorted : sorted.slice(0, FirstCards)).map(finding => <Card key={`${finding.name} ${finding.subject}`} finding={finding} list={list} guide={guide} />)}
      </div>
      {sorted.length > FirstCards && <button type="button" className="show-more" aria-expanded={isOpen} onClick={() => open(!isOpen)}>{isOpen ? t("findings.fewer") : t("findings.more", { count: sorted.length - FirstCards })}</button>}
    </section>
  );
}

/** The most urgent first, but one of each kind before the second of any, so that three cards say three things. */
function firstOfEach(findings: Finding[]): Finding[] {
  const place = (finding: Finding) => findings.filter(f => f.name === finding.name).indexOf(finding);
  const rank = ({ kind }: Finding) => urgency[kind] ?? 3;
  return findings.toSorted((a, b) => place(a) - place(b) || rank(a) - rank(b));
}

function Card({ finding, list, guide }: { finding: Finding; list: List; guide: Guide }) {
  const { title, figures, address, report, difference } = tell(finding, list, guide.insteadOf);
  const earns = guide.profitReport;
  const prices = earns && finding.tone === "Bad" && report === earns.name && mayOpen(earns.page) ? earns.page : null;
  const view = `findings.open.${report}`;
  return (
    <article className={`tone-${finding.tone.toLowerCase()}`}>
      <small>{t(`reports.subject.${subjectOfReport(report, guide)}`)}</small>
      <b className="much">{difference}</b>
      <h3>{title}</h3>
      <p>{figures}</p>
      <div className="card-actions">
        {prices && <button type="button" onClick={() => goTo(prices)}>{t("findings.change-price")}</button>}
        <a className={prices ? "plain-link" : "as-button"} href={address}>{prices || !isKnown(view) ? t("dashboard.report") : t(view as Word)}</a>
      </div>
    </article>
  );
}

function People({ all, list, guide }: { all: Finding[]; list: List; guide: Guide }) {
  return (
    <section>
      <h2>{t("findings.people")}</h2>
      <p className="hint">{t("findings.people.detail")}</p>
      <ul className="insights-people">
        {all.map(finding => {
          const { subject, figures, address } = tell(finding, list, guide.insteadOf);
          return <li key={`${finding.name} ${subject}`}><b>{subject}</b><span>{figures}</span><a className="plain-link" href={address}>{t("findings.open.people")}</a></li>;
        })}
      </ul>
    </section>
  );
}
