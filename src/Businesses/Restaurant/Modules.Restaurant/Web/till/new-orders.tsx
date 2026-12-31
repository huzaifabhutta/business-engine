// Orders for guests who sit at no table.

import { useEffect, useState } from "react";
import { type Answer, ask, newId, send } from "@screens/shared/engine";
import { Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { createDraft } from "../../Pages/draft.js";
import { t } from "../connection";
import { goTo } from "../orders/order";

type Contact = Answer<"FindContacts">[number];

const Pause = 200;
const Shortest = 3;
const isNumber = (text: string): boolean => /\d{3}/.test(text);

export function TakeawaySheet({ onClose }: { onClose: () => void }) {
  return (
    <Sheet title={t("new-takeaway")} onClose={onClose}>
      <Form onSend={async values => {
        const customer = values.text("customer");
        const { orderId } = createDraft("takeaway", customer ? { customer } : {});
        onClose();
        goTo("order", orderId);
      }}>
        <Field label={t("customer-name")}><input name="customer" maxLength={60} autoComplete="off" /></Field>
        <SendButton>{t("continue")}</SendButton>
      </Form>
    </Sheet>
  );
}

/** Whoever calls again is found by their number, and gives nothing twice. */
export function PhoneSheet({ onClose }: { onClose: () => void }) {
  const [text, setText] = useState("");
  const [found, setFound] = useState<{ text: string; contacts: Contact[] } | null>(null);

  // Null for a new customer, and nothing as long as nobody was chosen.
  const [chosen, setChosen] = useState<Contact | null>();
  const [isDelivery, setDelivery] = useState(false);
  useEffect(() => {
    let isLatest = true;
    const timer = setTimeout(async () => {
      const contacts = text.trim() ? await ask("FindContacts", { text }).catch(() => []) : [];
      if (isLatest) setFound({ text, contacts });
    }, Pause);
    return () => { isLatest = false; clearTimeout(timer); };
  }, [text]);

  const typed = text.trim();
  const choose = (contact: Contact | null) => { setChosen(contact); setFound(null); };
  return (
    <Sheet title={t("new-phone")} onClose={onClose}>
      <Form onSend={async values => {
        if (chosen === undefined) return choose(null);
        const contact = { contactId: chosen?.contactId ?? newId(), name: values.text("name"), phone: values.text("phone") || null };
        if (!chosen || chosen.name !== contact.name || chosen.phone !== contact.phone) await send("SaveContact", contact);
        const { orderId } = createDraft("phone", { customer: [contact.name, contact.phone].filter(part => part).join(", ") },
          { method: isDelivery ? "Delivery" : "Pickup", contactId: contact.contactId, address: isDelivery ? values.text("address") : null });
        onClose();
        goTo("order", orderId);
      }}>
        <Field label={t("find-customer")}><input type="search" required maxLength={60} autoComplete="off" value={text} onChange={event => setText(event.target.value)} /></Field>
        <div className="choices">
          {found?.contacts.map(contact => <button key={contact.contactId} type="button" onClick={() => choose(contact)}><strong>{contact.name}</strong><span dir="ltr">{contact.phone}</span></button>)}
          {found && found.text.trim().length >= Shortest && <button type="button" onClick={() => choose(null)}>{t("new-customer")}</button>}
        </div>
        {chosen !== undefined && (
          <div key={chosen?.contactId ?? "new"} className="fields">
            <Field label={t("name")}><input name="name" required maxLength={60} autoComplete="off" defaultValue={chosen?.name ?? (isNumber(typed) ? "" : typed)} /></Field>
            <Field label={t("phone-number")}><input name="phone" maxLength={20} autoComplete="off" inputMode="tel" dir="ltr" defaultValue={chosen?.phone ?? (isNumber(typed) ? typed : "")} /></Field>
          </div>
        )}
        <div className="segments">
          <label><input type="radio" name="method" checked={!isDelivery} onChange={() => setDelivery(false)} /><span>{t("pickup")}</span></label>
          <label><input type="radio" name="method" checked={isDelivery} onChange={() => setDelivery(true)} /><span>{t("delivery")}</span></label>
        </div>
        {isDelivery && <Field label={t("address")}><input name="address" required maxLength={200} autoComplete="off" /></Field>}
        <SendButton>{t("continue")}</SendButton>
      </Form>
    </Sheet>
  );
}
