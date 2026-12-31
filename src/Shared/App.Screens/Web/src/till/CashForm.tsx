import { useRef, useState } from "react";
import { flushSync } from "react-dom";
import { fromPaisa, rupees } from "../../../Pages/shared/amounts.js";
import { Field, Form, SendButton } from "../shared/Form";
import { Keypad } from "../shared/Keypad";
import { t } from "../shared/words";
import { type Part, typedAmount } from "./payment";
import type { WayProps } from "./PaymentPanel";

const Longest = 9;

/** The exact amount, and what people are likely to hand over. */
function likelyNotes(due: number): number[] {
  const up = (note: number) => Math.ceil(due / note) * note;
  return [...new Set([due, up(10_000), up(50_000), up(100_000), up(500_000)])].slice(0, 5);
}

/** Cash is counted into the hand, so the change is worked out here. */
export function CashForm({ bill, pay, invoiceButton, replaced }: WayProps) {
  const [text, setText] = useState("");
  const field = useRef<HTMLInputElement>(null);
  const due = bill.dueFor(["Cash"]);
  const given = text.trim() ? typedAmount(text) : due;
  const change = given === null || given < due ? null : given - due;
  const parts: Part[] = [{ method: "Cash", amount: due }];

  // Selected, so that the next key begins another amount.
  const use = (amount: number) => {
    flushSync(() => setText(fromPaisa(amount).replace(/\.00$/, "")));
    field.current?.focus({ preventScroll: true });
    field.current?.select();
  };
  return (
    <Form className="cash" onSend={async () => { if (change !== null) await pay(parts, change); }}>
      <div className="cash-given">
        <Field label={t("pay.received")} hint={t("pay.received-hint")}><input ref={field} inputMode="none" autoComplete="off" dir="ltr" value={text} onChange={event => setText(event.target.value)} /></Field>
        <div className="notes">{likelyNotes(due).map(amount => <button key={amount} type="button" onClick={() => use(amount)}>{rupees(amount)}</button>)}</div>
      </div>
      <Keypad field={field} value={text} longest={Longest} onChange={setText} last="00" />
      <div className="pay-foot">
        {replaced(["Cash"])}
        <p className="total"><span>{t("pay.change")}</span><strong>{change === null ? "–" : rupees(change)}</strong></p>
        <div className="pay-buttons">{invoiceButton(parts, due)}<SendButton disabled={change === null}>{t("pay.take", { amount: rupees(due) })}</SendButton></div>
      </div>
    </Form>
  );
}
