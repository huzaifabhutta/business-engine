import { useState } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask } from "../shared/engine";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { isKnown, t, type Word } from "../shared/words";
import { NumberSheet, SendAgainSheet } from "./DecisionSheets";

export type Invoice = Answer<"ReadTaxBacklog">["invoices"][number];
type Decision = { invoice: Invoice; by: "number" | "again" };

/** What a manager has to decide, and what is sent by itself. */
export function TaxPage() {
  const [backlog, readAgain] = useAnswer(() => ask("ReadTaxBacklog"));
  const [decision, setDecision] = useState<Decision | null>(null);
  useChanges(type => type === null || /^(sale|return|tax)\./.test(type) ? readAgain() : null);
  if (!backlog) return null;
  const open = backlog.invoices.filter(invoice => invoice.status !== "Pending");
  const waiting = backlog.invoices.filter(invoice => invoice.status === "Pending");
  const sheet = decision && { invoice: decision.invoice, onClose: () => setDecision(null), onSaved: readAgain };
  return (
    <>
      <h1>{t("tax")}</h1>
      <p className="hint">{t("tax.explain")}</p>
      {open.length === 0 ? <p className="empty">{t(backlog.isConnected ? "tax.none" : "tax.not-connected")}</p> : <Invoices invoices={open} onDecide={setDecision} />}
      <h2>{t("tax.waiting")} <bdi>{backlog.waitingCount}</bdi></h2>
      <p className="hint">{t("tax.waiting-explain")}</p>
      {waiting.length === 0 ? <p className="empty">{t("tax.none-waiting")}</p> : <Invoices invoices={waiting} />}
      {sheet && (decision.by === "number" ? <NumberSheet {...sheet} /> : <SendAgainSheet {...sheet} />)}
    </>
  );
}

function Invoices({ invoices, onDecide }: { invoices: Invoice[]; onDecide?: (decision: Decision) => void }) {
  return (
    <div className="report customers invoices">
      <table>
        <thead><tr><th scope="col">{t("tax.invoice")}</th><th scope="col">{t("tax.time")}</th><th scope="col" className="number">{t("tax.total")}</th><th scope="col">{t("tax.status")}</th>{onDecide && <td />}</tr></thead>
        <tbody>
          {invoices.map(invoice => (
            <tr key={invoice.documentId}>
              <th scope="row">
                <bdi>{invoice.invoiceNumber}</bdi>{invoice.kind === "CreditNote" && <span className="badge">{t("bills.return")}</span>}
                {invoice.originalInvoiceNumber && <small className="block">{t("tax.belongs-to")} <bdi>{invoice.originalInvoiceNumber}</bdi></small>}
              </th>
              <td><bdi>{dateAndTime(invoice.completedAt)}</bdi></td>
              <td className="number">{rupees(toPaisa(invoice.total))}</td>
              <td className="wraps"><Reason invoice={invoice} /></td>
              {onDecide && (
                <td className="row-actions">
                  <button type="button" className="quiet" onClick={() => onDecide({ invoice, by: "number" })}>{t("tax.enter")}</button>
                  <button type="button" className="quiet" onClick={() => onDecide({ invoice, by: "again" })}>{t("tax.again")}</button>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** Our own reasons have a code. Everything else are the words of the tax authority, which nobody translates. */
function Reason({ invoice: { reason } }: { invoice: Invoice }) {
  if (!reason) return t("tax.soon");
  return isKnown(`tax:${reason}`) ? t(`tax:${reason}` as Word) : <>{t("tax.answer")} <bdi>{reason}</bdi></>;
}
