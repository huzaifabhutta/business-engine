import { useState } from "react";
import { fromPaisa, toPaisa } from "../../../Pages/shared/amounts.js";
import { newId, send, type Site } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { canManage, type Customer, hasCredit } from "./account";

interface CustomerSheetProps {
  site: Site;
  customer?: Customer;
  onClose: () => void;
  onSaved: (contactId: string) => unknown;
}

/** The name and number of a customer, and for whoever may decide it, how much they may owe. */
export function CustomerSheet({ site, customer, onClose, onSaved }: CustomerSheetProps) {
  // The same ID for each try, so that a second one never adds a second customer.
  const [contactId] = useState(() => customer?.contactId ?? newId());
  const canLimit = canManage() && hasCredit(site);
  return (
    <Sheet title={customer?.name ?? t("customers.add")} onClose={onClose}>
      <Form onSend={async values => {
        const typed = values.text("limit").replace(/,/g, "");
        const limit = typed ? toPaisa(typed) : null;
        if (canLimit && typed && limit === null) return say(t("cash.amount-wrong"), "bad");
        await send("SaveContact", { contactId, name: values.text("name"), phone: values.text("phone") || null });
        const before = customer?.creditLimit ? toPaisa(customer.creditLimit) : null;
        if (canLimit && limit !== before) await send("SetCreditLimit", { contactId, limit: limit === null ? null : fromPaisa(limit) });
        say(t("saved"));
        onClose();
        await onSaved(contactId);
      }}>
        <Field label={t("name")}><input name="name" required maxLength={60} defaultValue={customer?.name} autoComplete="off" dir="auto" /></Field>
        <Field label={t("customers.phone")}><input name="phone" type="tel" maxLength={20} defaultValue={customer?.phone ?? ""} autoComplete="off" dir="ltr" /></Field>
        {canLimit && (
          <Field label={t("customers.limit")} hint={t("customers.limit-hint")}>
            <input name="limit" inputMode="decimal" maxLength={15} defaultValue={customer?.creditLimit ? fromPaisa(toPaisa(customer.creditLimit)).replace(/\.00$/, "") : ""} autoComplete="off" dir="ltr" />
          </Field>
        )}
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
