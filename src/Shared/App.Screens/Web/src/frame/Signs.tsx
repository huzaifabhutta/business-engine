// What a person notices on every page: the tax authority, the online copy, the main computer and the printers.

import { useEffect, useState } from "react";
import { goTo } from "../../../Pages/shared/applications.js";
import { dateAndTime } from "../../../Pages/shared/parts.js";
import { forgetPrinters, readPrinters } from "../../../Pages/shared/printers.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask } from "../shared/engine";
import { Sheet } from "../shared/Sheet";
import { useAnswer } from "../shared/useAnswer";
import { isKnown, t, type Word } from "../shared/words";

/** For whoever has to decide about invoices without a number. Nothing for a business that sends none. */
export function TaxSign() {
  const [backlog, readAgain] = useAnswer(() => ask("ReadTaxBacklog"), 15_000, { isQuiet: true });
  useChanges(change => change === null || change === "tax.result" ? readAgain() : null);
  if (!backlog || (!backlog.isConnected && backlog.invoices.length === 0)) return null;
  const count = backlog.invoices.filter(i => i.status !== "Pending").length;
  return (
    <button type="button" className={`quiet copy ${count ? "late" : "good"}`} aria-label={`${t("tax")}: ${count ? t("tax.count", { count }) : t("tax.none")}`} onClick={() => goTo("tax")}>
      {t("tax.short")} <bdi>{count || "✓"}</bdi>
    </button>
  );
}

/** When the online copy was last up to date. A tap explains it. */
export function CopySign() {
  const [state] = useAnswer(() => ask("ReadSyncState"), 15_000, { isQuiet: true });
  const [isOpen, setOpen] = useState(false);
  if (!state?.isStarted) return null;
  const isGood = isRecent(state.lastSuccessAt) && !state.differenceCount;
  const time = shortTime(state.lastSuccessAt);
  return (
    <>
      <button type="button" className={`quiet copy ${isGood ? "good" : "late"}`} aria-label={`${t("copy")}: ${t(isGood ? "copy.good" : "copy.look")}, ${time}`} onClick={() => setOpen(true)}>
        ☁ <bdi dir="ltr">{time}</bdi>
      </button>
      {isOpen && <Sheet title={t("copy")} onClose={() => setOpen(false)}><CopyFacts state={state} /></Sheet>}
    </>
  );
}

function CopyFacts({ state }: { state: Answer<"ReadSyncState"> }) {
  const { problem } = state;
  return (
    <div className="facts">
      <p>{t("copy.explain")}</p>
      <dl>
        <dt>{t("copy.last")}</dt><dd>{state.lastSuccessAt ? dateAndTime(state.lastSuccessAt) : t("copy.never")}</dd>
        <dt>{t("copy.waiting")}</dt><dd>{state.waitingCount}</dd>
        <dt>{t("copy.compared")}</dt><dd>{state.comparedAt ? dateAndTime(state.comparedAt) : t("copy.never")}</dd>
      </dl>
      {problem && <p className="warning">{isKnown(`copy:${problem}`) ? t(`copy:${problem}` as Word) : t("copy.problem", { code: problem })}</p>}
      {state.differenceCount > 0 && <p className="warning">{t("copy.differences", { count: state.differenceCount })}</p>}
    </div>
  );
}

// Short breaks are normal and nobody has to do anything about them.
const Late = 60 * 60 * 1000;
const isRecent = (time: string | null) => time !== null && Date.now() - new Date(time).getTime() < Late;

// The time of today, or the day if it is longer ago.
function shortTime(time: string | null): string {
  if (time === null) return "–";
  const [day = "", clock = ""] = dateAndTime(time).split(" ");
  return day === dateAndTime(Date.now()).split(" ")[0] ? clock : day;
}

/** While something about the main computer needs attention. It goes away by itself. */
export function HealthLine() {
  const [health] = useAnswer(() => ask("ReadHealth"), 30_000, { isQuiet: true });
  const [isOpen, setOpen] = useState(false);
  if (!health) return null;
  const { warnings, backupProblem, licensedUntil } = health;
  const say = (code: string) => t(code as Word, { date: licensedUntil ? dateAndTime(licensedUntil).split(" ")[0] ?? "" : "" });
  return (
    <>
      {warnings.length > 0 && <button type="button" className="health" onClick={() => setOpen(true)}>{warnings.map(code => <span key={code}>⚠ {say(code)}</span>)}</button>}
      {isOpen && (
        <Sheet title={t("health")} onClose={() => setOpen(false)}>
          <div className="facts">
            {warnings.map(code => (
              <section key={code}>
                <h3>{say(code)}</h3><p>{t(`${code}.do` as Word)}</p>
                {code === "health.no-backup" && backupProblem && <p className="warning">{isKnown(backupProblem) ? t(backupProblem as Word) : t("health.code", { code: backupProblem })}</p>}
              </section>
            ))}
          </div>
        </Sheet>
      )}
    </>
  );
}

/** While a printer needs help. Whoever stands next to it can do something about it. */
export function PrinterLine() {
  const [known] = useAnswer((): Promise<Answer<"ReadPrinters">> => readPrinters(), 5_000, { isQuiet: true });
  const [isOpen, setOpen] = useState(false);
  useEffect(() => forgetPrinters, []);
  const broken = known?.printers.filter(p => p.problem) ?? [];
  return (
    <>
      {broken.length > 0 && <button type="button" className="printer-state" onClick={() => setOpen(true)}>{broken.map(p => <span key={p.name}>⚠ <bdi>{p.name}</bdi>: {t(`printer.${p.problem}` as Word)}</span>)}</button>}
      {isOpen && (
        <Sheet title={t("printers")} onClose={() => setOpen(false)}>
          <div className="facts">
            {broken.map(p => <section key={p.name}><h3><bdi>{p.name}</bdi>: {t(`printer.${p.problem}` as Word)}</h3><p>{t(`printer.${p.problem}.do` as Word)}</p></section>)}
          </div>
        </Sheet>
      )}
    </>
  );
}
