// Somebody known pays later, all of it or what is left after some cash.

import { useEffect, useRef, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { type Answer, ask } from "../shared/engine";
import { ActionButton, Field, Form, SendButton } from "../shared/Form";
import { sayProblem } from "../shared/messages";
import { t } from "../shared/words";
import { paisa, typedAmount } from "./payment";
import type { WayProps } from "./PaymentPanel";

type Customer = Answer<"ReadCustomer">["customer"];
type Contact = Answer<"FindContacts">[number];

const Shortest = 3;
const Pause = 200;

const read = async (contactId: string): Promise<Customer> => (await ask("ReadCustomer", { contactId, after: null })).customer;

export function AccountForm({ customerId, ...way }: WayProps & { customerId: string | null }) {
  const [customer, setCustomer] = useState<Customer | null>(null);
  useEffect(() => {
    let isOpen = true;
    if (customerId) read(customerId).then(found => { if (isOpen) setCustomer(found); }, sayProblem);
    return () => { isOpen = false; };
  }, [customerId]);
  return (
    <div className="pay-account">
      {customer ? <Charge {...way} customer={customer} change={() => setCustomer(null)} /> : <Search choose={async contact => setCustomer(await read(contact.contactId))} />}
    </div>
  );
}

function Search({ choose }: { choose: (contact: Contact) => Promise<void> }) {
  const [text, setText] = useState("");
  const [found, setFound] = useState<Contact[] | null>(null);
  useEffect(() => {
    let isLatest = true;
    const timer = setTimeout(async () => {
      try {
        const contacts = text.trim().length < Shortest ? null : await ask("FindContacts", { text });
        if (isLatest) setFound(contacts);
      } catch (problem) { if (isLatest) sayProblem(problem); }
    }, Pause);
    return () => { isLatest = false; clearTimeout(timer); };
  }, [text]);
  return (
    <>
      <input type="search" autoComplete="off" dir="auto" placeholder={t("customers.find")} aria-label={t("customers.find")} value={text} onChange={event => setText(event.target.value)} />
      <div className="rows">
        {found?.length === 0 && <p className="empty">{t("customers.not-found")}</p>}
        {found?.map(one => <ActionButton key={one.contactId} className="row" run={() => choose(one)}><strong><bdi>{one.name}</bdi></strong>{one.phone && <bdi dir="ltr">{one.phone}</bdi>}</ActionButton>)}
      </div>
      <p className="hint">{t("customers.find-hint")}</p>
    </>
  );
}

/** How much more this customer may owe, and what of it is paid in cash now. */
function Charge({ bill, pay, replaced, customer, change }: WayProps & { customer: Customer; change: () => void }) {
  const [cash, setCash] = useState("");
  const field = useRef<HTMLInputElement>(null);
  useEffect(() => field.current?.focus({ preventScroll: true }), []);
  const { creditLimit } = customer;
  const due = bill.dueFor(["CustomerCredit"]);
  const left = creditLimit === null ? 0 : paisa(creditLimit) - paisa(customer.balance);
  const now = cash.trim() ? typedAmount(cash) : 0;
  const later = now === null || now < 0 || now >= due ? null : due - now;
  const isTooMuch = later !== null && later > left;
  return (
    <Form onSend={async () => { if (now !== null && later !== null) await pay([{ method: "Cash", amount: now }, { method: "CustomerCredit", amount: later }], 0, customer.contactId); }}>
      <div className="row account-customer">
        <div><strong><bdi>{customer.name}</bdi></strong>{customer.phone && <small><bdi dir="ltr">{customer.phone}</bdi></small>}</div>
        <button type="button" onClick={change}>{t("customers.change")}</button>
      </div>
      <dl className="figures">
        <div><dt>{t("customers.balance")}</dt><dd>{rupees(paisa(customer.balance))}</dd></div>
        <div><dt>{t("customers.available")}</dt><dd>{creditLimit === null ? "–" : rupees(Math.max(0, left))}</dd></div>
      </dl>
      <Field label={t("pay.account-cash")} hint={t("pay.account-cash-hint")}><input ref={field} inputMode="decimal" autoComplete="off" dir="ltr" maxLength={15} value={cash} onChange={event => setCash(event.target.value)} /></Field>
      {replaced(["CustomerCredit"])}
      {creditLimit === null ? <p className="warning">{t("customers.no-credit")}</p> : isTooMuch && <p className="warning">{t("customers.over-limit")}</p>}
      <div className="pay-buttons">
        <SendButton disabled={creditLimit === null || later === null || isTooMuch}>{later === null ? t("pay.account") : t("pay.account-charge", { amount: rupees(later) })}</SendButton>
      </div>
    </Form>
  );
}
