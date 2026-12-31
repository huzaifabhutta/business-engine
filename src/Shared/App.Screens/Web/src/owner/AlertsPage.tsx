// What needs the owner: discounts that the staff wait for, and what does not add up.

import { useSyncExternalStore } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { Attention } from "../dashboard/Attention";
import type { Entry } from "../dashboard/entry";
import type { Guide } from "../reports";
import type { Site } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { say } from "../shared/messages";
import { clockTime, dayText } from "../shared/text";
import { ask, sendTo, t } from "./connection";
import type { Branch } from "./OwnerApplication";
import { type SiteQuestion, useQuestions } from "./questions";

interface AlertsPageProps {
  site: Site;
  guide: Guide;
  sites: Branch[];

  /** Support looks, and answers nothing. */
  isVisitor: boolean;
  goTo: (siteId: string, hash: string) => void;
}

const paisa = (amount: string): number => toPaisa(amount) ?? 0;

export function AlertsPage({ site, guide, sites, isVisitor, goTo }: AlertsPageProps) {
  const questions = useQuestions();
  return (
    <div className="alerts">
      <section className="panel requests">
        <h2>{t("alerts.waiting")}</h2>
        {questions?.length === 0 && <p className="empty">{t("alerts.none")}</p>}
        <ul>{questions?.map(one => <Request key={one.question.questionId} request={one} hasSite={sites.length > 1} canAnswer={!isVisitor} />)}</ul>
      </section>
      <Attention site={site} guide={guide} more={() => findMoney(sites, goTo)} />
    </div>
  );
}

function Request({ request: { siteId, siteName, question }, hasSite, canAnswer }: { request: SiteQuestion; hasSite: boolean; canAnswer: boolean }) {
  const { questionId, amount, total, reason, place, askedBy, askedAt, endsAt } = question;
  const answer = (isApproved: boolean) => async () => {
    await sendTo(siteId, "AnswerOwnerQuestion", { questionId, isApproved });
    say(t(isApproved ? "alerts.approved" : "alerts.declined"));
  };
  return (
    <li>
      <div className="request-head">
        <strong>{t("alerts.discount", { percent: total ? percentOf(amount, total) : "" }).trim()}{place && <>, <bdi>{place}</bdi></>}</strong>
        <b>{rupees(paisa(amount))}</b>
        <small><bdi>{askedBy}</bdi>: <bdi>{reason}</bdi>{hasSite && <> · <bdi>{siteName}</bdi></>}</small>
        <small><bdi>{clockTime(askedAt)}</bdi> · {t("alerts.until", { time: clockTime(endsAt) })}</small>
      </div>
      {canAnswer && (
        <div className="request-answers">
          <ActionButton className="main" run={answer(true)}>{t("alerts.approve")}</ActionButton>
          <ActionButton run={answer(false)}>{t("alerts.decline")}</ActionButton>
        </div>
      )}
    </li>
  );
}

const percentOf = (amount: string, total: string): string => `${Number((paisa(amount) / paisa(total) * 100).toFixed(1))}%`;

/** Cash that was short at the last closing, and card payments that did not arrive, of every branch. */
async function findMoney(sites: Branch[], goTo: AlertsPageProps["goTo"]): Promise<Entry[]> {
  const { date } = await ask("ReadNight", { date: null });
  const before = new Date(`${date}T00:00:00Z`);
  before.setUTCDate(before.getUTCDate() - 1);
  const yesterday = before.toISOString().slice(0, 10);
  const [nights, missing] = await Promise.all([
    Promise.all([yesterday, date].map(async day => (await ask("ReadNight", { date: day })).sites.map(night => ({ day, night })))),
    ask("ReadMissingMoney", { date }),
  ]);
  const nameOf = (siteId: string) => sites.find(s => s.siteId === siteId)?.name;
  return [
    ...nights.flat().filter(({ night }) => night.difference !== null && paisa(night.difference) < 0 && nameOf(night.siteId)).map(({ day, night }): Entry => ({
      key: `short ${night.siteId} ${day}`, title: t("alerts.short", { amount: rupees(-paisa(night.difference!)) }), detail: `${night.name} · ${dayText(day)}`,
      action: t("attention.review"), run: () => { location.hash = `#/night/${day}`; },
    })),
    ...missing.filter(one => nameOf(one.siteId)).map((one): Entry => ({
      key: `missing ${one.siteId} ${one.method}`, title: t("alerts.not-received", { method: t(`method.${one.method}`) }), detail: `${nameOf(one.siteId)} · ${rupees(paisa(one.amount))}`,
      action: t("attention.review"), run: () => goTo(one.siteId, `#/money/${one.method}/${one.from}/${date}/Missing`),
    })),
  ];
}

function onOtherPage(changed: () => void): () => void {
  window.addEventListener("hashchange", changed);
  return () => window.removeEventListener("hashchange", changed);
}

/** Over every other page, as long as somebody waits. */
export function RequestsNotice() {
  const questions = useQuestions();
  const isOpen = useSyncExternalStore(onOtherPage, () => location.hash.startsWith("#/alerts"));
  return questions && questions.length > 0 && !isOpen
    ? <a className="requests-notice" href="#/alerts">{t("alerts.some", { count: questions.length })}</a> : null;
}
