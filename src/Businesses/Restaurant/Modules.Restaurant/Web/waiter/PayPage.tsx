import { useState } from "react";
import { rupees, toPaisa } from "@pages/shared/amounts.js";
import { showReceipt } from "@pages/shared/receipt.js";
import { may } from "@screens/shared/engine";
import { ActionButton, Choice, Field, Form, SendButton } from "@screens/shared/Form";
import { titleOf, totalOf } from "../../Pages/data.js";
import { t } from "../connection";
import { Head } from "./Head";
import { goHome, goTo, siteNow } from "./order";
import { SplitSheet } from "./SplitSheet";
import { type Method, type Payment, usePayment } from "./usePayment";

/** Whether this person takes money away from the counter. Without it, the bill is only read out. */
const canTake = (): boolean => may("payments.collect") && siteNow().parts?.includes("collecting") === true;

/** What guests pay in cash and by card, before they decide, and then the payment. */
export function PayPage({ orderId }: { orderId: string }) {
  const payment = usePayment(orderId);
  const [kind, setKind] = useState<"cash" | "digital" | null>(null);
  const { order } = payment;
  if (!order) return null;
  const title = titleOf(order);
  if (kind === "cash") return <CashPayment payment={payment} title={title} back={() => setKind(null)} />;
  if (kind === "digital") return <DigitalPayment payment={payment} title={title} back={() => setKind(null)} />;
  return <Bill payment={payment} title={title} choose={setKind} back={() => order.invoice ? goHome() : goTo("order", orderId)} />;
}

function Bill({ payment, title, choose, back }: { payment: Payment; title: string; choose: (kind: "cash" | "digital") => void; back: () => void }) {
  const [isSplitting, setSplitting] = useState(false);
  const { order, dueFor, taxFor } = payment;
  const { invoice, content: { lines, advances } } = order!;
  const [cash, digital] = [dueFor("Cash"), dueFor("Card")];
  const isAllowed = canTake();
  const row = (kind: "cash" | "digital", method: Method, due: number | null) => {
    const [name, amount, tax] = [t(`pay.${kind}`), <strong key="amount">{due === null ? "" : rupees(due)}</strong>, <small key="tax">{due === null ? "" : t("pay.tax", { amount: rupees(taxFor(method) ?? 0) })}</small>];
    return isAllowed ? <button type="button" disabled={due === null} onClick={() => choose(kind)}><span>{name}</span>{amount}{tax}</button> : <p><span>{name}</span>{amount}{tax}</p>;
  };
  return (
    <div className="hand">
      <Head title={t("waiter.bill-of", { place: title })} back={back}><small>{t("total")} {rupees(totalOf(lines))}</small></Head>
      <div className="hand-body">
        {invoice && <p className="warning">{t("pay.awaiting")} · <bdi>{invoice.invoiceNumber}</bdi></p>}
        <div className="hand-totals">{row("cash", "Cash", cash)}{row("digital", "Card", digital)}</div>
        {cash !== null && digital !== null && cash > digital && <p className="hand-note">{t("waiter.cheaper", { amount: rupees(cash - digital) })}</p>}
        {!isAllowed && <p className="hand-note">{t("pay.not-here")}</p>}
        <div className="hand-more">
          {invoice && isAllowed && <button type="button" onClick={() => showReceipt(invoice.saleId, { isAgain: true })}>{t("pay.print-again")}</button>}
          {!invoice && advances.length === 0 && (lines.length > 1 || Number(lines[0]?.quantity) > 1) && <button type="button" onClick={() => setSplitting(true)}>{t("pay.by-dish")}</button>}
        </div>
      </div>
      {isSplitting && <SplitSheet order={order!} payment={payment} onClose={() => setSplitting(false)} />}
    </div>
  );
}

const PrintFirst = ({ payment, method }: { payment: Payment; method: Method }) => payment.order!.invoice ? null
  : <ActionButton run={() => payment.printInvoice(method)}>{t("pay.print-invoice")}</ActionButton>;

const Replaced = ({ payment, method }: { payment: Payment; method: Method }) => payment.isReplaced(method) ? <p className="warning">{t("pay.invoice-replaced")}</p> : null;

const notes = [5000, 1000, 500, 100];

function CashPayment({ payment, title, back }: { payment: Payment; title: string; back: () => void }) {
  const [text, setText] = useState("");
  const due = payment.dueFor("Cash");
  if (due === null) return null;
  const received = text.trim() ? toPaisa(text.replace(/,/g, "")) : 0;
  const more = (received ?? 0) - due;
  const add = (rupee: number) => setText(String(((received ?? 0) + rupee * 100) / 100));
  return (
    <div className="hand">
      <Head title={`${t("pay.cash")}, ${title}`} back={back} />
      <div className="hand-body">
        <div className="hand-sums">
          <p><span>{t("waiter.due")}</span><strong>{rupees(due)}</strong></p>
          <Field label={t("pay.received")}><input inputMode="decimal" autoComplete="off" dir="ltr" value={text} onChange={event => setText(event.target.value)} /></Field>
        </div>
        <div className="hand-notes">
          {notes.map(note => <button key={note} type="button" className={`note-${note}`} onClick={() => add(note)}>+ {rupees(note * 100)}</button>)}
          <button type="button" className="dark" onClick={() => setText(String(due / 100))}>{t("pay.exact")}</button>
          <button type="button" onClick={() => setText("")}>{t("waiter.clear")}</button>
        </div>
        <p className={more < 0 ? "hand-change missing" : "hand-change"} aria-live="polite"><span>{t(more < 0 ? "waiter.remaining" : "pay.change")}</span><strong>{rupees(Math.abs(more))}</strong></p>
        <Replaced payment={payment} method="Cash" />
        <p className="hand-note">{t("waiter.held-hint", { amount: rupees(due) })}</p>
      </div>
      <div className="hand-foot">
        <div className="hand-actions">
          <PrintFirst payment={payment} method="Cash" />
          <ActionButton className="main" disabled={received === null || more < 0} run={() => payment.pay("Cash", null, more)}>{t("waiter.record-cash")}</ActionButton>
        </div>
      </div>
    </div>
  );
}

const methods = ["Card", "Raast", "Wallet"] as const;

function DigitalPayment({ payment, title, back }: { payment: Payment; title: string; back: () => void }) {
  const due = payment.dueFor("Card");
  if (due === null) return null;
  return (
    <Form className="hand" onSend={values => payment.pay(values.text("method") as Method, values.text("reference") || null, 0)}>
      <Head title={`${t("pay.digital")}, ${title}`} back={back} />
      <div className="hand-body">
        <p className="hand-change"><span>{t("waiter.terminal")}</span><strong>{rupees(due)}</strong></p>
        <Choice name="method" label={t("column.PaymentMethod")} chosen="Card" options={methods.map(value => ({ value, words: t(`method.${value}`) }))} />
        <Field label={t("waiter.approval-code")} hint={t("pay.reference-hint")}><input name="reference" className="hand-code" maxLength={12} inputMode="numeric" autoComplete="off" dir="ltr" /></Field>
        <Replaced payment={payment} method="Card" />
      </div>
      <div className="hand-foot">
        <div className="hand-actions">
          <PrintFirst payment={payment} method="Card" />
          <SendButton>{t("waiter.record")}</SendButton>
        </div>
      </div>
    </Form>
  );
}
