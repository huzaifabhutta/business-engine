import { useState } from "react";
import { rupees, toPaisa } from "@pages/shared/amounts.js";
import { may } from "@screens/shared/engine";
import { ActionButton, Choice, Field, Form, SendButton } from "@screens/shared/Form";
import { textOf } from "@screens/till/discount";
import { DiscountLine } from "@screens/till/PaymentPanel";
import { type Bill, type BillNow, digital, type Method, useBill } from "@screens/till/payment";
import { showReceipt } from "@screens/till/receipt";
import { titleOf, totalOf } from "../../Pages/data.js";
import { t } from "../connection";
import { goHome, goTo, type OpenOrder, siteNow } from "../orders/order";
import { SplitSheet } from "../orders/SplitSheet";
import { amongOwnCash, type Payment, usePayment } from "../orders/usePayment";
import { Head } from "./Head";

/** Whether this person takes money away from the counter. Without it, the bill is only read out. */
const canTake = (): boolean => may("payments.collect") && siteNow().parts?.includes("collecting") === true;

interface WayProps {
  payment: Payment;
  bill: BillNow;
  title: string;
  back: () => void;
}

/** What guests pay in cash and by card, before they decide, and then the payment. */
export function PayPage({ orderId }: { orderId: string }) {
  const payment = usePayment(orderId, amongOwnCash);
  return payment.order && payment.bill && <Paying payment={payment} order={payment.order} asked={payment.bill} />;
}

function Paying({ payment, order, asked }: { payment: Payment; order: OpenOrder; asked: Bill }) {
  const bill = useBill(asked, payment.version);
  const [kind, setKind] = useState<"cash" | "digital" | null>(null);
  const way: WayProps = { payment, bill, title: titleOf(order), back: () => setKind(null) };
  if (kind === "cash") return <CashPayment {...way} />;
  if (kind === "digital") return <DigitalPayment {...way} />;
  return <BothTotals {...way} order={order} asked={asked} choose={setKind} back={() => order.invoice ? goHome() : goTo("order", order.content.orderId)} />;
}

function BothTotals({ payment, bill, title, order, asked, choose, back }: WayProps & { order: OpenOrder; asked: Bill; choose: (kind: "cash" | "digital") => void }) {
  const [isSplitting, setSplitting] = useState(false);
  const { invoice, content: { lines, advances = [] } } = order;
  const saved = bill.dueFor(["Cash"]) - bill.dueFor(["Card"]);
  const isAllowed = canTake();
  const row = (kind: "cash" | "digital", method: Method) => {
    const content = <><span>{t(`pay.${kind}`)}</span><strong>{bill.isReady && rupees(bill.dueFor([method]))}</strong><small>{bill.isReady && t("pay.tax", { amount: rupees(bill.taxFor([method])) })}</small></>;
    return isAllowed ? <button type="button" disabled={!bill.isReady} onClick={() => choose(kind)}>{content}</button> : <p>{content}</p>;
  };
  return (
    <div className="hand">
      <Head title={t("waiter.bill-of", { place: title })} back={back}><small>{t("total")} {rupees(totalOf(lines))}</small></Head>
      <div className="hand-body">
        {invoice && <p className="warning">{t("pay.awaiting")} · <bdi>{invoice.invoiceNumber}</bdi></p>}
        <div className="hand-totals">{row("cash", "Cash")}{row("digital", "Card")}</div>
        {bill.isReady && saved > 0 && <p className="hand-note">{t("waiter.cheaper", { amount: rupees(saved) })}</p>}
        {!isAllowed && <p className="hand-note">{t("pay.not-here")}</p>}
        {isAllowed && bill.isReady && !invoice && <DiscountLine bill={bill} asked={asked} />}
        <div className="hand-more">
          {invoice && isAllowed && <button type="button" onClick={() => showReceipt(invoice.saleId, { isAgain: true })}>{t("pay.print-again")}</button>}
          {!invoice && advances.length === 0 && (lines.length > 1 || Number(lines[0]?.quantity) > 1) && <button type="button" onClick={() => setSplitting(true)}>{t("pay.by-dish")}</button>}
        </div>
      </div>
      {isSplitting && <SplitSheet order={order} payment={payment} onClose={() => setSplitting(false)} />}
    </div>
  );
}

const partsOf = (bill: BillNow, method: Method, reference: string | null = null) => bill.paymentsOf([{ method, amount: bill.dueFor([method]), reference }]);

const PrintFirst = ({ payment, bill, method }: { payment: Payment; bill: BillNow; method: Method }) => bill.invoice ? null
  : <ActionButton run={() => payment.printInvoice(partsOf(bill, method), textOf(bill.off))}>{t("pay.print-invoice")}</ActionButton>;

const Replaced = ({ bill, method }: { bill: BillNow; method: Method }) => bill.isReplaced([method]) ? <p className="warning">{t("pay.invoice-replaced")}</p> : null;

const notes = [5000, 1000, 500, 100];

function CashPayment({ payment, bill, title, back }: WayProps) {
  const [text, setText] = useState("");
  const due = bill.dueFor(["Cash"]);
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
        <Replaced bill={bill} method="Cash" />
        <p className="hand-note">{t("waiter.held-hint", { amount: rupees(due) })}</p>
      </div>
      <div className="hand-foot">
        <div className="hand-actions">
          <PrintFirst payment={payment} bill={bill} method="Cash" />
          <ActionButton className="main" disabled={received === null || more < 0} run={() => payment.pay(partsOf(bill, "Cash"), more, textOf(bill.off))}>{t("waiter.record-cash")}</ActionButton>
        </div>
      </div>
    </div>
  );
}

function DigitalPayment({ payment, bill, title, back }: WayProps) {
  return (
    <Form className="hand" onSend={values => payment.pay(partsOf(bill, values.text("method") as Method, values.text("reference")), 0, textOf(bill.off))}>
      <Head title={`${t("pay.digital")}, ${title}`} back={back} />
      <div className="hand-body">
        <p className="hand-change"><span>{t("waiter.terminal")}</span><strong>{rupees(bill.dueFor(["Card"]))}</strong></p>
        <Choice name="method" label={t("column.PaymentMethod")} chosen="Card" options={digital.map(value => ({ value, words: t(`method.${value}`) }))} />
        <Field label={t("waiter.approval-code")} hint={t("pay.reference-hint")}><input name="reference" className="hand-code" maxLength={12} inputMode="numeric" autoComplete="off" dir="ltr" /></Field>
        <Replaced bill={bill} method="Card" />
      </div>
      <div className="hand-foot">
        <div className="hand-actions">
          <PrintFirst payment={payment} bill={bill} method="Card" />
          <SendButton>{t("waiter.record")}</SendButton>
        </div>
      </div>
    </Form>
  );
}
