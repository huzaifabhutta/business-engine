// The bill of a table: all of it at once, or each guest for their own dishes.

import { useState } from "react";
import { count, lineTotal, rupees } from "@pages/shared/amounts.js";
import { may } from "@screens/shared/engine";
import { Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { PaymentPanel } from "@screens/till/PaymentPanel";
import { showReceipt } from "@screens/till/receipt";
import { hasTables, minutesOf, titleOf, totalOf } from "../../Pages/data.js";
import { t } from "../connection";
import { goTo, siteNow } from "../orders/order";
import { SplitSheet } from "../orders/SplitSheet";
import { amongSales, type Payment, usePayment } from "../orders/usePayment";

export function PayPage({ orderId }: { orderId: string }) {
  const payment = usePayment(orderId, amongSales);
  const { order, bill, version } = payment;
  if (!order || !bill) return null;
  const site = siteNow();
  const canTake = Boolean(site.isStation) && may("sales.sell");
  return (
    <>
      <Ordered payment={payment} canTake={canTake} />
      <PaymentPanel key={`${order.version} ${order.invoice?.saleId}`} bill={bill} version={version} canTake={canTake}
        hasCredit={site.parts?.includes("credit")} customerId={order.content.fulfilment.contactId} finish={payment.pay} issue={order.invoice ? null : payment.printInvoice} />
    </>
  );
}

function Ordered({ payment, canTake }: { payment: Payment; canTake: boolean }) {
  const [open, setOpen] = useState<"split" | "cancel" | null>(null);
  const { invoice, content: { orderId, lines, advances = [], attributes } } = payment.order!;
  const back = () => invoice ? goTo(hasTables() && attributes?.table ? "tables" : "others") : goTo("order", orderId);
  const close = () => setOpen(null);
  return (
    <section className="basket">
      <div>
        <div className="basket-head">
          <button type="button" className="quiet round" aria-label={t("back")} onClick={back}>←</button><h1>{titleOf(payment.order)}</h1>
        </div>
        {invoice && <p className="invoice-note warning"><span>{t("pay.awaiting")} · {t("minutes", { count: minutesOf(payment.order) })}</span><bdi>{invoice.invoiceNumber}</bdi></p>}
      </div>
      <ul className="lines plain-lines">
        {lines.map(line => <li key={line.lineId}><span className="line-count">{count(line.quantity)}</span><span className="line-name">{line.name}</span><span className="line-total">{rupees(lineTotal(line))}</span></li>)}
      </ul>
      <div className="basket-foot">
        <p className="total"><span>{t("total")}</span><strong>{rupees(totalOf(lines))}</strong></p>
        {invoice && canTake && (
          <div className="pair invoice-actions">
            <button type="button" onClick={() => showReceipt(invoice.saleId, { isAgain: true })}>{t("pay.print-again")}</button>
            <button type="button" onClick={() => setOpen("cancel")}>{t("pay.cancel-invoice")}</button>
          </div>
        )}
        {!invoice && advances.length === 0 && (lines.length > 1 || Number(lines[0]?.quantity) > 1) && <button type="button" onClick={() => setOpen("split")}>{t("pay.by-dish")}</button>}
      </div>
      {open === "split" && <SplitSheet order={payment.order!} payment={payment} onClose={close} />}
      {open === "cancel" && (
        <Sheet title={t("pay.cancel-invoice")} onClose={close}>
          <Form onSend={async values => { await payment.cancelInvoice(values.text("reason")); close(); }}>
            <p>{t("pay.cancel-invoice-hint")}</p>
            <Field label={t("cancel-why")}><input name="reason" required maxLength={200} autoComplete="off" /></Field>
            <SendButton className="danger">{t("pay.cancel-invoice")}</SendButton>
          </Form>
        </Sheet>
      )}
    </section>
  );
}
