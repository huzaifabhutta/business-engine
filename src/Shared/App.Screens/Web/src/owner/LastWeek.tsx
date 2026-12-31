import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { isolate, isSayable, tell } from "../../../Pages/shared/findings.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask } from "../shared/engine";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t } from "./connection";
import type { SiteNight } from "./NightPage";

type List = Answer<"ReadFindings">;

interface LastWeekProps {
  site: SiteNight;
  instead?: Record<string, string>;

  /** Opens a page of this branch, which can be another one than the one that is chosen above. */
  open: (hash: string) => void;
}

/** The last whole week of a branch, with the most that stands out in it. */
export function LastWeek({ site: { siteId, lastSunday }, instead, open }: LastWeekProps) {
  const [week, readAgain] = useAnswer(() => ask("ReadFindings", { siteId, weeks: 1, to: lastSunday }), undefined, { about: lastSunday });
  useChanges(change => change === null ? readAgain() : null);
  if (!week) return null;
  const most = mostOf(week);
  return (
    <section className="last-week">
      <h3>{t("night.last-week")}</h3>
      <small>{t("findings.period", { from: isolate(dayText(week.from)), to: isolate(dayText(week.to)) })}</small>
      <strong className="week-total">{rupees(toPaisa(week.total) ?? 0)}</strong>
      {!week.isComplete && <p className="warning">{t("findings.not-complete")}</p>}
      {most.length > 0 && (
        <div className="findings">
          {most.map(finding => {
            const { title, figures, address } = tell(finding, week, instead);
            return (
              <div key={title} className={`tone-${finding.tone.toLowerCase()}`}>
                <a className="row" href={address} onClick={event => { event.preventDefault(); open(address); }}><span><strong>{title}</strong><small>{figures}</small></span></a>
              </div>
            );
          })}
        </div>
      )}
      <button type="button" onClick={() => open(`#/findings/1/${week.to}`)}>{t("night.last-week-more")}</button>
    </section>
  );
}

/** The first bad and the first good one. Something neutral only counts if there is nothing else. */
function mostOf({ findings }: List): List["findings"] {
  const first = (tone: string) => findings.filter(isSayable).filter(finding => finding.tone === tone).slice(0, 1);
  const most = [...first("Bad"), ...first("Good")];
  return most.length > 0 ? most : first("Notice");
}
