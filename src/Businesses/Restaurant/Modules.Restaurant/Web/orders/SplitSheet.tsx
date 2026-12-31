import { useState } from "react";
import { count, rupees, toPaisa, toThousandths } from "@pages/shared/amounts.js";
import { ask, codeOf, newId } from "@screens/shared/engine";
import { Form, SendButton } from "@screens/shared/Form";
import { sayProblem } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { useAnswer } from "@screens/shared/useAnswer";
import { t } from "../connection";
import type { OpenOrder } from "./order";
import { Steps } from "./Steps";
import type { Payment } from "./usePayment";

/** One guest pays for their own dishes. */
export function SplitSheet({ order, payment, onClose }: { order: OpenOrder; payment: Payment; onClose: () => void }) {
  // The same IDs until it is done, so that a second try after a lost answer splits nothing twice.
  const [newOrderId] = useState(newId);
  const [parts, setParts] = useState(() => order.content.lines.map(line => ({ line, whole: toThousandths(line.quantity) ?? 0, chosen: 0, newLineId: newId() })));
  const chosen = parts.filter(part => part.chosen > 0);
  const quantityOf = (part: { chosen: number }) => count(part.chosen / 1000);
  const [price] = useAnswer(async () => chosen.length > 0 ? ask("PriceSale", { lines: chosen.map(part => ({ ...part.line, quantity: quantityOf(part) })), subjectId: null, billDiscount: "0" }) : null,
    undefined, { about: parts.map(part => part.chosen).join() });
  const step = (index: number, by: number) => setParts(parts.map((part, i) => i === index ? { ...part, chosen: Math.min(part.whole, Math.max(0, part.chosen + by)) } : part));
  return (
    <Sheet title={t("pay.by-dish")} onClose={onClose}>
      <Form onProblem={problem => { if (codeOf(problem) !== "order.split-inexact") onClose(); if (codeOf(problem) === "order.split-inexact") sayProblem(problem); else payment.failed(problem); }}
        onSend={async () => {
          if (parts.every(part => part.chosen === part.whole)) { onClose(); return; }
          await payment.split(chosen.map(part => ({ lineId: part.line.lineId, quantity: quantityOf(part), newLineId: part.newLineId })), newOrderId);
        }}>
        <p className="hint">{t("pay.by-dish-hint")}</p>
        <ul className="split">
          {parts.map((part, index) => (
            <li key={part.line.lineId}>
              <span className="line-name">{part.line.name}<small>{t("pay.of", { count: count(part.line.quantity) })}</small></span>
              <Steps count={quantityOf(part)} name={part.line.name} less={part.chosen > 0 ? () => step(index, -1000) : null} more={() => step(index, 1000)} />
            </li>
          ))}
        </ul>
        <div className="split-total">
          {price && chosen.length > 0 ? <><span>{t("pay.cash")} <strong>{rupees(toPaisa(price.cash.total) ?? 0)}</strong></span><span>{t("pay.digital")} <strong>{rupees(toPaisa(price.digital.total) ?? 0)}</strong></span></> : <span>{t("pay.choose-dishes")}</span>}
        </div>
        <SendButton disabled={chosen.length === 0}>{t("pay.these")}</SendButton>
      </Form>
    </Sheet>
  );
}
