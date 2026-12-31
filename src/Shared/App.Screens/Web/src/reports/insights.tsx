// What stands out in some weeks: the few changes that matter most, what to do with each item, when customers come, and whom to look at.

import { type ReactNode, useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { goTo, mayOpen } from "../../../Pages/shared/applications.js";
import { isAboutPerson, isSayable, tell } from "../../../Pages/shared/findings.js";
import type { Part } from "../blocks/layout";
import type { Guide } from "../reports";
import { type Answer, ask, may } from "../shared/engine";
import { isKnown, t, type Word } from "../shared/words";
import { ItemGroups } from "./ItemGroups";
import { addressOf, subjectOfReport } from "./ReportsPage";
import { WeekHours } from "./WeekHours";

export type List = Answer<"ReadFindings">;
export type Finding = List["findings"][number];

const Hours = "SalesByHour";
const FirstCards = 3;

// These stand beside the week that shows them.
const aboutWeek = ["BusiestTime", "QuietDay"];

// What costs money comes before what takes time, and both come before how often something is ordered.
const urgency: Record<string, number> = { Money: 0, Percent: 1, Minutes: 2 };

export interface Known {
  list: List;

  /** Null if there are too few orders to say anything. */
  hours: Answer<"RunReport"> | null;
  profits: Answer<"RunReport"> | null;
}

export async function readInsights(guide: Guide, weeks: number, to: string | null): Promise<Known> {
  const list = await ask("ReadFindings", { siteId: api.device().siteId, weeks, to });

  // Before there are enough orders, chance explains nearly everything.
  if (list.bills < list.fewestBills) return { list, hours: null, profits: null };
  const run = (name: string) => ask("RunReport", { name, siteIds: [api.device().siteId], from: list.from, to: list.to });

  // The engine refuses it to whoever may not see what an item earns.
  const profit = guide.profitReport;
  const [hours, profits] = await Promise.all([run(Hours), profit && may(profit.needs) ? run(profit.name) : null]);
  return { list, hours, profits };
}

const maySeeProfit = ({ profitReport }: Guide) => profitReport !== undefined && may(profitReport.needs);

export const insightParts = (guide: Guide): Part[] => [
  { name: "changes", title: t("findings.first"), width: 6 },
  ...(maySeeProfit(guide) ? [{ name: "item-groups", title: t("findings.groups"), width: 3 } as const] : []),
  { name: "week", title: t("findings.week"), width: maySeeProfit(guide) ? 3 : 4 }, { name: "people", title: t("findings.people"), width: 6 },
];

/** What each of these blocks shows, by its name. */
export function insightBlocks({ list, hours, profits }: Known, weeks: number, guide: Guide): Record<string, ReactNode> {
  if (!hours) return Object.fromEntries(insightParts(guide).map(({ name, title }) => [name, <section key={name} className="insight"><h2>{title}</h2><p>{ordersNeeded(list)}</p></section>]));

  // What is about everything stands in the first sentence.
  const known = list.findings.filter(f => f.subject !== null && isSayable(f));
  const people = known.filter(isAboutPerson);
  const week = known.filter(f => aboutWeek.includes(f.name));
  return {
    changes: <Changes all={known.filter(f => !people.includes(f) && !week.includes(f))} list={list} guide={guide} />,
    "item-groups": profits && guide.profitReport && <ItemGroups table={profits} report={guide.profitReport} list={list} />,
    week: (
      <WeekHours table={hours} weeks={weeks} address={addressOf(Hours, list.from, list.to)}>
        {week.map(finding => { const { title, figures } = tell(finding, list); return <li key={finding.name}><b>{title}</b> <span>{figures}</span></li>; })}
      </WeekHours>
    ),
    people: people.length > 0 && <People all={people} list={list} guide={guide} />,
  };
}

export const ordersNeeded = ({ bills, fewestBills }: List): string => t("findings.orders-needed", { bills, needed: fewestBills });

function Changes({ all, list, guide }: { all: Finding[]; list: List; guide: Guide }) {
  const [isOpen, open] = useState(false);
  if (all.length === 0) return <section className="insight"><h2>{t("findings.first")}</h2><p className="insights-note">{t("findings.nothing")}</p></section>;
  const sorted = [...firstOfEach(all.filter(f => f.tone === "Bad")), ...firstOfEach(all.filter(f => f.tone === "Notice")), ...firstOfEach(all.filter(f => f.tone === "Good"))];
  const isAllGood = sorted[0]!.tone === "Good";
  return (
    <section className="insight">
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
    <section className="insight">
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
