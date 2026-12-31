import { useState } from "react";
import { fromPaisa, rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { newId, send } from "../shared/engine";
import { Choice, Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { type Customer, paisaOf } from "./account";

const methods = ["Cash", "Card", "Raast", "Wallet", "BankTransfer", "Cheque"] as const;

/** Money for what a customer owes. The slip comes right after it. */
export function PaymentSheet({ customer, onClose }: { customer: Customer; onClose: () => void }) {
  const [paymentId] = useState(newId);
  const balance = paisaOf(customer.balance);
  const [typed, setTyped] = useState(() => balance > 0 ? fromPaisa(balance).replace(/\.00$/, "") : "");
  const amount = typed.trim() ? toPaisa(typed.replace(/,/g, "")) : null;
  const isValid = amount !== null && amount > 0;
  return (
    <Sheet title={t("customers.pay")} onClose={onClose}>
      <Form onSend={async values => {
        if (!isValid) return say(t("cash.amount-wrong"), "bad");
        const method = methods.find(m => m === values.text("method")) ?? "Cash";
        await send("ReceiveCustomerPayment", { contactId: customer.contactId, payment: { method, amount: fromPaisa(amount), reference: values.text("reference") || null }, paymentId });
        onClose();
        say(t("customers.paid"));
        location.hash = `#/customers/${customer.contactId}/payment/${paymentId}`;
      }}>
        <p className="total"><span>{t("customers.balance")}</span><strong>{rupees(balance)}</strong></p>
        <Field label={t("customers.amount")}><input name="amount" required inputMode="decimal" maxLength={15} value={typed} onChange={event => setTyped(event.target.value)} autoComplete="off" dir="ltr" /></Field>
        <Choice name="method" label={t("column.PaymentMethod")} chosen="Cash" options={methods.map(method => ({ value: method, words: t(`method.${method}`) }))} />
        <Field label={t("pay.reference")} hint={t("customers.reference-hint")}><input name="reference" maxLength={60} autoComplete="off" dir="ltr" /></Field>
        <p className="total"><span>{t("customers.afterwards")}</span><strong>{isValid ? rupees(balance - amount) : "–"}</strong></p>
        <SendButton disabled={!isValid}>{t("customers.pay")}</SendButton>
      </Form>
    </Sheet>
  );
}
