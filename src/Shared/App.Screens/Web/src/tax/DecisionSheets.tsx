// What a manager decides about one invoice.

import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { send } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import type { Invoice } from "./TaxPage";

interface Props { invoice: Invoice; onClose: () => void; onSaved: () => Promise<void> }

const Facts = ({ invoice }: { invoice: Invoice }) => <p className="total"><bdi>{invoice.invoiceNumber}</bdi><strong>{rupees(toPaisa(invoice.total))}</strong></p>;

export function NumberSheet({ invoice, onClose, onSaved }: Props) {
  return (
    <Sheet title={t("tax.enter")} onClose={onClose}>
      <Form onSend={async values => {
        await send("EnterTaxNumber", { documentId: invoice.documentId, taxNumber: values.text("number") });
        onClose();
        say(t("tax.entered"));
        await onSaved();
      }}>
        <Facts invoice={invoice} />
        <p>{t("tax.enter-explain")}</p>
        <Field label={t("tax.number")}><input name="number" required maxLength={40} autoComplete="off" autoCapitalize="characters" spellCheck={false} dir="ltr" /></Field>
        <SendButton>{t("tax.save")}</SendButton>
      </Form>
    </Sheet>
  );
}

export function SendAgainSheet({ invoice, onClose, onSaved }: Props) {
  const isUncertain = invoice.status === "Uncertain";
  return (
    <Sheet title={t("tax.again")} onClose={onClose}>
      <Form onSend={async () => {
        await send("SendInvoiceAgain", { documentId: invoice.documentId });
        onClose();
        say(t("tax.sent-again"));
        await onSaved();
      }}>
        <Facts invoice={invoice} />
        <p className={isUncertain ? "warning" : undefined}>{t(isUncertain ? "tax.again-uncertain" : "tax.again-refused")}</p>
        <SendButton className={isUncertain ? "danger" : "main"}>{t(isUncertain ? "tax.not-there" : "tax.again")}</SendButton>
      </Form>
    </Sheet>
  );
}
