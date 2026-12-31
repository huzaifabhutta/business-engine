// The cash of the day. The expected amount never reaches this page before the counted one was sent, so nobody can count towards it.

import { useState } from "react";
import { fromPaisa, rupees } from "../../../Pages/shared/amounts.js";
import { goTo } from "../../../Pages/shared/applications.js";
import { nameOf } from "../../../Pages/shared/names.js";
import { ownPrinter } from "../../../Pages/shared/printers.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask, type Command, deviceId, may, send } from "../shared/engine";
import { Form, SendButton } from "../shared/Form";
import { sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dateAndTime, dayText } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t, type Word } from "../shared/words";
import { CountSheet, DrawerSheet, type Holder, type MoveKind, MoveSheet, type Person, ReceiveSheet } from "./cash-sheets";
import { paisa } from "./payment";

type Day = Answer<"ReadOpenDay">;
type Result = Awaited<ReturnType<typeof send<"CloseDay">>>;
type DueInvoice = NonNullable<Day["dueInvoices"]>[number];

/** On which page an order is paid. */
export type PayAt = ((orderId: string) => string) | null;

type Open = { kind: "move"; move: MoveKind } | { kind: "drawer" } | { kind: "receive"; person: Person } | { kind: "count"; holder: Holder } | { kind: "close" };

// What was counted already, so that a look at another page does not lose it.
const counted = new Map<string, number>();
const keyOf = (day: Day, holder: Holder): string => `${day.businessDate} ${holder.holderId}`;

export function CashPage({ payAt }: { payAt: PayAt }) {
  const [answer, readAgain] = useAnswer(async () => {
    const [day, hasDrawer] = await Promise.all([ask("ReadOpenDay"), ownPrinter().then(printer => printer?.hasDrawer === true, () => false)]);
    return { day, hasDrawer };
  });
  const [open, setOpen] = useState<Open | null>(null);
  const [closed, setClosed] = useState<{ result: Result; names: Map<string, string> } | null>(null);
  useChanges(change => change === null || /^(sale|cash|order|day)\./.test(change) ? readAgain().catch(sayProblem) : null);
  if (closed) return <Closed {...closed} goOn={() => { setClosed(null); readAgain().catch(sayProblem); }} />;
  if (!answer) return null;

  const { day, hasDrawer } = answer;
  const { held = [], moves = [], dueInvoices = [] } = day;
  const holders: Holder[] = day.holders.length > 0 ? day.holders : [{ holderId: deviceId(), name: t("cash.this-drawer"), hasOpeningFloat: false }];
  const own = day.holders.find(holder => holder.holderId === deviceId());
  const date = dayText(day.businessDate);
  const close = () => setOpen(null);
  const move = (kind: MoveKind) => () => setOpen({ kind: "move", move: kind });
  const closeDay = async () => {
    const counts: Command<"CloseDay">["counts"] = holders.map(holder => ({ holderId: holder.holderId, counted: fromPaisa(counted.get(keyOf(day, holder))!) }));
    const result = await send("CloseDay", { businessDate: day.businessDate, counts });
    counted.clear();
    close();
    setClosed({ result, names: new Map(holders.map(holder => [holder.holderId, holder.name])) });
  };
  return (
    <>
      <section>
        <h1>{t("cash.day", { date })}</h1>
        <div className="actions">
          {!day.isEarlier && !own?.hasOpeningFloat && <button type="button" className="main" onClick={move("OpeningFloat")}>{t("cash.OpeningFloat")}</button>}
          {!day.isEarlier && <button type="button" onClick={move("PaidIn")}>{t("cash.PaidIn")}</button>}
          {!day.isEarlier && <button type="button" onClick={move("PaidOut")}>{t("cash.PaidOut")}</button>}
          {hasDrawer && <button type="button" onClick={() => setOpen({ kind: "drawer" })}>{t("cash.open-drawer")}</button>}
        </div>
        {day.isEarlier && <p className="warning">{t("cash.earlier", { date })}</p>}
        {day.canClose === false && <p className="warning">{t("cash.not-started", { date })}</p>}
      </section>
      {held.length > 0 && <Held people={held} receive={person => setOpen({ kind: "receive", person })} />}
      <DueInvoices invoices={dueInvoices} payAt={payAt} />
      {moves.length > 0 && (
        <section>
          <h1>{t("cash.moves")}</h1>
          <div className="rows">
            {moves.map((one, i) => (
              <div key={i} className="row bill">
                <div>
                  <strong>{t(one.isAccountPayment ? "cash.AccountPayment" : `cash.${one.kind}`)}</strong>{one.reason && <bdi>{`: ${one.reason}`}</bdi>}
                  <small><bdi>{dateAndTime(one.movedAt)}</bdi> · {nameOf(one.operatorId) ?? "–"}</small>
                </div>
                <strong>{rupees(paisa(one.amount), one.kind === "PaidOut" ? "\u2212" : "")}</strong>
              </div>
            ))}
          </div>
        </section>
      )}
      {day.canClose !== false && <section>
        <h1>{t("cash.close")}</h1>
        <p className="hint">{t("cash.close-hint")}</p>
        {own && !own.hasOpeningFloat && !day.isEarlier && <p className="warning">{t("cash.no-float")}</p>}
        {day.openOrders > 0 && <p className="warning">{t("cash.open-orders", { count: day.openOrders })}</p>}
        <div className="rows">
          {holders.map(holder => {
            const amount = counted.get(keyOf(day, holder));
            return (
              <div key={holder.holderId} className="row">
                <div><strong>{holder.name}</strong><small>{amount === undefined ? t("cash.not-counted") : t("cash.counted", { amount: rupees(amount) })}</small></div>
                <button type="button" onClick={() => setOpen({ kind: "count", holder })}>{t("cash.count")}</button>
              </div>
            );
          })}
        </div>
        <div className="actions"><button type="button" className="main" disabled={holders.some(holder => !counted.has(keyOf(day, holder)))} onClick={() => setOpen({ kind: "close" })}>{t("cash.close")}</button></div>
      </section>}

      {open?.kind === "move" && <MoveSheet kind={open.move} onSaved={readAgain} onClose={close} />}
      {open?.kind === "drawer" && <DrawerSheet onClose={close} />}
      {open?.kind === "receive" && <ReceiveSheet person={open.person} whenDone={readAgain} onClose={close} />}
      {open?.kind === "count" && <CountSheet holder={open.holder} before={counted.get(keyOf(day, open.holder))} onCounted={amount => counted.set(keyOf(day, open.holder), amount)} onClose={close} />}
      {open?.kind === "close" && (
        <Sheet title={t("cash.close")} onClose={close}>
          <Form onSend={closeDay}>
            <p>{t("cash.close-sure", { date })}</p>
            {held.length > 0 && <p className="warning">{t("cash.still-held", { names: held.map(person => `${person.name} ${rupees(paisa(person.amount))}`).join(", ") })}</p>}
            <SendButton>{t("cash.close")}</SendButton>
          </Form>
        </Sheet>
      )}
    </>
  );
}

function Held({ people, receive }: { people: Person[]; receive: (person: Person) => void }) {
  return (
    <section>
      <h1>{t("cash.held")}</h1>
      <p className="hint">{t("cash.held-hint")}</p>
      <div className="rows">
        {people.map(person => (
          <div key={person.userId} className="row" data-holder={person.userId}>
            <div><strong>{person.name}</strong><small>{person.offeredAt ? t("cash.offered", { time: dateAndTime(person.offeredAt) }) : t("cash.not-offered")}</small></div>
            <strong>{rupees(paisa(person.amount))}</strong>
            {paisa(person.amount) > 0 && <button type="button" className={person.offeredAt ? "main" : undefined} onClick={() => receive(person)}>{t("cash.receive")}</button>}
          </div>
        ))}
      </div>
    </section>
  );
}

function Closed({ result, names, goOn }: { result: Result; names: Map<string, string>; goOn: () => void }) {
  return (
    <>
      <section>
        <h1>{t("cash.closed", { date: dayText(result.businessDate) })}</h1>
        <div className="cards">
          {result.holders.map(holder => {
            const difference = paisa(holder.difference);
            return (
              <div key={holder.holderId} className={`card result ${difference === 0 ? "exact" : "off-by"}`}>
                <span>{names.get(holder.holderId)}</span>
                <strong className="result-amount">{difference === 0 ? t("cash.exact") : t(difference < 0 ? "cash.missing" : "cash.too-much", { amount: rupees(Math.abs(difference)) })}</strong>
                <small>{t("cash.expected", { amount: rupees(paisa(holder.expected)) })}</small>
                <small>{t("cash.counted", { amount: rupees(paisa(holder.counted)) })}</small>
              </div>
            );
          })}
        </div>
      </section>
      <DueInvoices invoices={result.dueInvoices ?? []} payAt={null} />
      <section>
        <div className="actions">
          {may("reports.view") && <button type="button" className="main" onClick={() => goTo("reports", "SalesSummary", result.businessDate, result.businessDate)}>{t("cash.to-reports")}</button>}
          <button type="button" onClick={goOn}>{t("cash.next-day")}</button>
        </div>
      </section>
    </>
  );
}

/** Nobody has paid them, so no drawer counts them. */
function DueInvoices({ invoices, payAt }: { invoices: DueInvoice[]; payAt: PayAt }) {
  if (invoices.length === 0) return null;
  return (
    <section>
      <h1>{t("cash.due")}</h1>
      <p className="hint">{t("cash.due-hint")}</p>
      <div className="rows">
        {invoices.map(invoice => {
          const { orderId } = invoice;
          const content = (
            <>
              <div>
                <strong>{invoice.notes.length > 0 ? invoice.notes.map(note => `${t(`receipt.${note.label}` as Word)} ${note.value}`).join(", ") : <bdi>{invoice.invoiceNumber}</bdi>}</strong>
                <small><bdi>{invoice.invoiceNumber}</bdi> · <bdi>{dateAndTime(invoice.issuedAt)}</bdi> · {nameOf(invoice.operatorId) ?? "–"}</small>
              </div>
              <strong>{rupees(paisa(invoice.amount))}</strong>
            </>
          );
          return payAt && orderId ? <button key={invoice.saleId} type="button" className="row bill" onClick={() => { location.hash = payAt(orderId); }}>{content}</button>
            : <div key={invoice.saleId} className="row bill">{content}</div>;
        })}
      </div>
    </section>
  );
}
