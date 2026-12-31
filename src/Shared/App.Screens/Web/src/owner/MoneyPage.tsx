// Card, Raast and wallet money: what arrived, what is still missing, and what nobody can place without a person.

import { type ReactNode, useRef, useState } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { useChanges } from "../shared/changes";
import { dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask, t } from "./connection";
import { ImportSheet } from "./ImportSheet";
import { AsideSheet, DecideSheet, EnterSheet, MatchedSheet, TermsSheet } from "./money-sheets";

export type Settlements = Answer<"ReadSettlements">;
export type Received = Settlements["received"][number];
export type Expected = Settlements["expected"][number];
type Terms = Settlements["terms"][number];

export const methods = ["Card", "Raast", "Wallet"] as const;
export type Method = typeof methods[number];

// The first one that has something is what an owner should look at first.
const states = ["Unknown", "Missing", "Waiting", "Matched", "SetAside"] as const;
type State = typeof states[number];

const ShownAtOnce = 50;
export const money = (amount: string): string => rupees(toPaisa(amount) ?? 0);

interface MoneyPageProps {
  method: Method;

  /** Without dates, the last month. */
  from: string | null;
  to: string | null;
  chosen: string | null;
  sites: { siteId: string; name: string }[];
}

const isState = (text: string | null): text is State => states.some(state => state === text);
const go = (...parts: (string | null)[]) => { location.hash = `#/money/${parts.filter(part => part).join("/")}`; };

export function MoneyPage({ method, from, to, chosen: asked, sites }: MoneyPageProps) {
  const [chosen, setChosen] = useState(isState(asked) ? asked : null);
  const [open, setOpen] = useState<Received | "import" | "enter" | "terms" | null>(null);
  const newest = useRef<Settlements | null>(null);

  // What is matched can be thousands of payments, so it is only fetched for whoever wants to see it.
  const withMatched = chosen === "Matched";
  const [answer, readAgain] = useAnswer(async () => {
    const info = await ask("ReadSettlements", { method, from, to, withMatched });
    newest.current = info;
    return { info, withMatched };
  }, undefined, { about: String(withMatched) });
  useChanges(readAgain);
  const info = answer?.info;
  const [first, last] = [from ?? info?.from ?? "", to ?? info?.to ?? ""];
  const changeDay = (a: string, b: string) => { if (a && b) go(method, a, b, chosen); };
  const totals = new Map(info && [...info.payments, ...info.money.filter(one => one.status !== "Matched")].map(total => [total.status as State, total]));
  const state = chosen ?? states.find(one => totals.has(one)) ?? "Waiting";
  const terms = info?.terms.find(one => one.startsOn <= info.today);
  const choose = (one: State) => { history.replaceState(null, "", `#/money/${method}/${first}/${last}/${one}`); setChosen(one); };
  const close = () => setOpen(null);
  const sheet = info && { info, method, sites, onClose: close, whenDone: readAgain, find: (id: string) => newest.current?.received.find(one => one.settlementId === id) };
  return (
    <>
      <div className="groups">{methods.map(one => <button key={one} type="button" aria-pressed={one === method} onClick={() => go(one, from, to)}>{t(`method.${one}`)}</button>)}</div>
      <div className="pair">
        <input key={`from ${first}`} type="date" aria-label={t("reports.from")} defaultValue={first} onChange={event => changeDay(event.target.value, last)} />
        <input key={`to ${last}`} type="date" aria-label={t("reports.to")} defaultValue={last} onChange={event => changeDay(first, event.target.value)} />
      </div>
      {info && (
        <div className="money-place">
          <div className="tiles">
            {states.map(one => {
              const total = totals.get(one);
              return (
                <button key={one} type="button" className={total && (one === "Unknown" || one === "Missing") ? "tile bad" : "tile"} aria-pressed={one === state} onClick={() => choose(one)}>
                  <span>{t(`money:${one}`)}</span><strong>{total?.count ?? 0}</strong><small>{money(total?.amount ?? "0")}</small>
                </button>
              );
            })}
          </div>
          <div className="actions">
            <button type="button" className="main" onClick={() => setOpen("import")}>{t("money.import")}</button>
            <button type="button" onClick={() => setOpen("enter")}>{t("money.enter")}</button>
            <button type="button" onClick={() => setOpen("terms")}>{t("money.terms")}</button>
          </div>
          <p className="hint">{terms ? termsText(terms) : t("money.no-terms")}</p>
          <section>
            <h1>{t(`money:${state}`)}</h1>
            <p className="hint">{t(`money:${state}-explain`)}</p>
            {(state !== "Matched" || answer.withMatched) && <MoneyList key={state} rows={rowsOf(state)} />}
          </section>
        </div>
      )}
      {sheet && open === "import" && <ImportSheet method={method} onClose={close} whenDone={readAgain} />}
      {sheet && open === "enter" && <EnterSheet {...sheet} />}
      {sheet && open === "terms" && <TermsSheet {...sheet} />}
      {sheet && open !== null && typeof open === "object" && (
        open.status === "Unknown" ? <DecideSheet {...sheet} received={open} /> : open.status === "Matched" ? <MatchedSheet {...sheet} received={open} /> : <AsideSheet {...sheet} received={open} />
      )}
    </>
  );

  function rowsOf(which: State): ReactNode[] {
    if (!info) return [];
    if (which === "Missing" || which === "Waiting") {
      return info.expected.filter(one => one.status === which).map(one => (
        <div key={`${one.documentId} ${one.position}`} className="row"><div><strong>{money(one.amount)}</strong><InvoiceText payment={one} sites={sites} /></div></div>
      ));
    }
    return info.received.filter(one => one.status === which && (!one.payment || which !== "Matched" || (one.payment.date >= first && one.payment.date <= last)))
      .map(one => <ReceivedRow key={one.settlementId} received={one} sites={sites} open={() => setOpen(one)} />);
  }
}

/** A month can have thousands. Nobody reads them all, and a phone would be slow. */
function MoneyList({ rows }: { rows: ReactNode[] }) {
  const [shown, setShown] = useState(ShownAtOnce);
  if (rows.length === 0) return <p className="empty">{t("reports.empty")}</p>;
  return (
    <>
      <div className="rows money-list">{rows.slice(0, shown)}</div>
      {rows.length > shown && <button type="button" onClick={() => setShown(shown + ShownAtOnce)}>{t("money.more")}</button>}
    </>
  );
}

function ReceivedRow({ received, sites, open }: { received: Received; sites: MoneyPageProps["sites"]; open: () => void }) {
  const { status, candidates, payment, lastDecision } = received;
  return (
    <button type="button" className="row" onClick={open}>
      <div><strong>{money(received.amount)}</strong><small><ArrivalText received={received} /></small>{payment && <InvoiceText payment={payment} sites={sites} />}</div>
      {status === "Unknown" && candidates.length > 0 && <span>{candidates.length === 1 ? t("money.one-possible") : t("money.possible", { count: candidates.length })}</span>}
      {status === "SetAside" && <bdi>{lastDecision?.reason}</bdi>}
    </button>
  );
}

export function InvoiceText({ payment, sites }: { payment: Pick<Expected, "siteId" | "invoiceNumber" | "date" | "reference">; sites: MoneyPageProps["sites"] }) {
  const site = sites.length > 1 && sites.find(one => one.siteId === payment.siteId)?.name;
  return (
    <small>{t("money.bill")} <bdi>{payment.invoiceNumber}</bdi> · <bdi>{dayText(payment.date)}</bdi>{payment.reference && <> · <bdi>{payment.reference}</bdi></>}{site && <> · <bdi>{site}</bdi></>}</small>
  );
}

export const ArrivalText = ({ received: { date, reference } }: { received: Received }) =>
  <>{t("money.arrived")} <bdi>{dayText(date)}</bdi>{reference && <> · <bdi>{reference}</bdi></>}</>;

export const termsText = (terms: Terms): string =>
  t("money.terms-now", { date: dayText(terms.startsOn), percent: Number(terms.feePercent), fixed: money(terms.fixedFee), days: terms.normalDays });
