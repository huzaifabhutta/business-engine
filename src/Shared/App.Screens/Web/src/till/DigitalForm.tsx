import { useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { Field, Form, SendButton } from "../shared/Form";
import { t } from "../shared/words";
import { digital, type Method, type Part } from "./payment";
import type { WayProps } from "./PaymentPanel";

/** With a card, a transfer or a phone. The machine takes the money, and this notes it. */
export function DigitalForm({ bill, pay, invoiceButton, replaced }: WayProps) {
  const [method, setMethod] = useState<Method>(() => digital.find(one => one === bill.planned[0]?.method) ?? digital[0]);
  const [reference, setReference] = useState("");
  const due = bill.dueFor(["Card"]);
  const parts: Part[] = [{ method, amount: due, reference: reference.trim() }];
  return (
    <Form onSend={() => pay(parts)}>
      <div className="segments">
        {digital.map(one => <label key={one}><input type="radio" name="method" checked={one === method} onChange={() => setMethod(one)} /><span>{t(`method.${one}`)}</span></label>)}
      </div>
      <Field label={t("pay.reference")} hint={t("pay.reference-hint")}><input maxLength={60} autoComplete="off" dir="ltr" value={reference} onChange={event => setReference(event.target.value)} /></Field>
      {replaced(["Card"])}
      <div className="pay-buttons">{invoiceButton(parts, due)}<SendButton>{t("pay.take", { amount: rupees(due) })}</SendButton></div>
    </Form>
  );
}
