// How sales went in one sentence, and below it what stands out, as each person arranged it.

import type { ReactNode } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { isolate } from "../../../Pages/shared/findings.js";
import { Blocks, EditBar, EditButton } from "../blocks/Blocks";
import { useLayout } from "../blocks/layout";
import type { Guide } from "../reports";
import { useChanges } from "../shared/changes";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t, type Word } from "../shared/words";
import { insightBlocks, insightParts, type List, ordersNeeded, readInsights } from "./insights";

const lengths = { 4: "findings.four-weeks", 1: "findings.one-week" } as const;

interface InsightsPageProps { guide: Guide; weeks: keyof typeof lengths; to: string | null }

export function InsightsPage({ guide, weeks, to }: InsightsPageProps) {
  const [known, readAgain] = useAnswer(() => readInsights(guide, weeks, to));

  // Sales of today change nothing here. What an owner sees far away can still be arriving.
  useChanges(change => change === null ? readAgain() : null);
  const layout = useLayout("findings", [{ name: "lead", title: t("findings.trend"), width: 6 }, ...insightParts(guide)]);
  const canShow = layout && known?.hours;
  return (
    <>
      {canShow && <EditBar layout={layout} />}
      <div className="insights-head">
        <h1>{t("findings")}</h1>
        <div className="groups">
          {([4, 1] as const).map(length => <button key={length} type="button" aria-pressed={length === weeks} onClick={() => { location.hash = `#/findings/${length}`; }}>{t(lengths[length])}</button>)}
        </div>
        {canShow && <EditButton layout={layout} />}
      </div>
      {canShow && <Blocks layout={layout} contents={{ lead: <Lead list={known.list} />, ...insightBlocks(known, weeks, guide) }} />}
      {known && !known.hours && <><Lead list={known.list} /><TooEarly list={known.list} /></>}
    </>
  );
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

function TooEarly({ list }: { list: List }) {
  const words = ordersNeeded(list);
  return (
    <section className="insights-early">
      <h2>{t("findings.TooFewSales")}</h2>
      <p>{t("findings.orders-needed.detail")}</p>
      <progress value={list.bills} max={list.fewestBills} aria-label={words} />
      <small>{words}</small>
    </section>
  );
}
