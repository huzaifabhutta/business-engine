// What works and what does not, in plain sentences. Each one opens the report that shows the same figures.

import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import * as api from "../../../Pages/shared/api.js";
import { isolate, isSayable, tell } from "../../../Pages/shared/findings.js";
import type { Guide } from "../reports";
import { useChanges } from "../shared/changes";
import { type Answer, ask } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";

type List = Answer<"ReadFindings">;

const tones = ["Bad", "Good", "Notice"] as const;
const lengths = { 4: "findings.four-weeks", 1: "findings.one-week" } as const;

interface InsightsPageProps { guide: Guide; weeks: keyof typeof lengths; to: string | null }

export function InsightsPage({ guide, weeks, to }: InsightsPageProps) {
  const [list, readAgain] = useAnswer(() => ask("ReadFindings", { siteId: api.device().siteId, weeks, to }));

  // Sales of today change nothing here. What an owner sees far away can still be arriving.
  useChanges(change => change === null ? readAgain() : null);
  const known = list?.findings.filter(isSayable) ?? [];
  return (
    <>
      <h1>{t("findings")}</h1>
      <div className="groups">
        {([4, 1] as const).map(length => <button key={length} type="button" aria-pressed={length === weeks} onClick={() => { location.hash = `#/findings/${length}`; }}>{t(lengths[length])}</button>)}
      </div>
      {list && (
        <div className="findings">
          <Summary list={list} weeks={weeks} />
          {tones.map(tone => {
            const mine = known.filter(f => f.tone === tone);
            return mine.length > 0 && (
              <section key={tone} className={`tone-${tone.toLowerCase()}`}>
                <h2>{t(`findings.${tone}`)}</h2>
                <div className="rows">{mine.map(finding => <Sentence key={`${finding.name} ${finding.subject}`} finding={finding} list={list} guide={guide} />)}</div>
              </section>
            );
          })}
          {known.length === 0 && <p className="empty">{t("findings.nothing")}</p>}
        </div>
      )}
    </>
  );
}

function Summary({ list, weeks }: { list: List; weeks: keyof typeof lengths }) {
  return (
    <section className="findings-summary">
      <p>{t("findings.period", { from: isolate(dayText(list.from)), to: isolate(dayText(list.to)) })}</p>
      <dl className="figures">
        <div><dt>{t("findings.sold")}</dt><dd>{rupees(toPaisa(list.total) ?? 0)}</dd></div>
        {list.earlierTotal !== null && <div><dt>{t("findings.sold-before", { weeks: t(lengths[weeks]) })}</dt><dd>{rupees(toPaisa(list.earlierTotal) ?? 0)}</dd></div>}
      </dl>
      {!list.isComplete && <p className="warning">{t("findings.not-complete")}</p>}
      {list.comparison !== "Compared" && <p className="warning">{t(`findings.${list.comparison}`)}</p>}
    </section>
  );
}

function Sentence({ finding, list, guide }: { finding: List["findings"][number]; list: List; guide: Guide }) {
  const { title, figures, address } = tell(finding, list, guide.insteadOf);
  return <a className="row" href={address}><span><strong>{title}</strong><small>{figures}</small></span></a>;
}
