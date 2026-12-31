import { useRef, useState } from "react";
import { count, rupees } from "../../../Pages/shared/amounts.js";
import { type Answer, ask, newId, type Person, send } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { Stepper } from "../shared/Stepper";
import { t } from "../shared/words";
import { askForApproval, needsApproval, type Send } from "./approval";
import { type Method, paisa } from "./payment";
import { showReceipt } from "./receipt";
import { leftOf, type Sale } from "./SalesPage";

const usual: Method[] = ["Cash", "Card", "Raast", "Wallet"];

/** What of a sale comes back, and how the money is returned. */
export function ReturnSheet({ sale, staff, onClose }: { sale: Sale; staff: Person[]; onClose: () => void }) {
  // The same one until it worked. If the answer got lost, nothing is paid back twice.
  const [returnId] = useState(newId);
  const lines = sale.lines.filter(line => leftOf(line) > 0);
  const [chosen, setChosen] = useState<Record<string, number>>({});
  const [price, setPrice] = useState<Answer<"PriceReturn"> | null>(null);
  const asked = useRef(0);
  const linesOf = (now: Record<string, number>) => Object.entries(now).filter(([, quantity]) => quantity > 0).map(([saleLineId, quantity]) => ({ saleLineId, quantity: String(quantity / 1000), isBackInStock: false }));

  const step = (line: Sale["lines"][number], by: number) => () => {
    const next = { ...chosen, [line.lineId]: Math.min(leftOf(line), Math.max(0, (chosen[line.lineId] ?? 0) + by)) };
    setChosen(next);
    setPrice(null);
    const mine = ++asked.current;
    if (linesOf(next).length > 0) ask("PriceReturn", { saleId: sale.documentId, lines: linesOf(next) }).then(answer => { if (mine === asked.current) setPrice(answer); }, sayProblem);
  };
  const methods: Method[] = sale.payments.some(p => p.method === "CustomerCredit") ? [...usual, "CustomerCredit"] : usual;
  return (
    <Sheet title={t("bills.take-back")} onClose={onClose}>
      <Form onSend={async values => {
        if (!price) return;
        const method = values.text("method") as Method;
        const work = async (sendAs: Send, reason: string) => {
          await sendAs("ReturnGoods", { return: { returnId, saleId: sale.documentId, lines: linesOf(chosen), refunds: [{ method, amount: price.total, reference: null }], reason } });
          showReceipt(returnId, { home: "bills", amount: method === "Cash" ? paisa(price.total) : 0, amountTitle: "bills.give" });
        };
        const reason = values.text("reason");
        try { await work(send, reason); } catch (problem) {
          if (!needsApproval(problem)) throw problem;
          askForApproval({
            staff, needs: "sales.return", work, givenReason: reason,
            words: { title: t("bills.take-back"), explain: t("bills.approval"), why: t("bills.why"), go: t("bills.pay-back") },
          });
        }
        onClose();
      }}>
        <ul className="split">
          {lines.map(line => (
            <li key={line.lineId}>
              <span className="line-name">{line.name}<small>{t("bills.of", { count: count(leftOf(line) / 1000) })}</small></span>
              <Stepper count={count((chosen[line.lineId] ?? 0) / 1000)} less={step(line, -1000)} more={step(line, 1000)} />
            </li>
          ))}
        </ul>
        <Field label={t("bills.why")}><input name="reason" required maxLength={200} autoComplete="off" /></Field>
        <Field label={t("bills.how")}><select name="method" defaultValue={sale.payments[0]?.method}>{methods.map(method => <option key={method} value={method}>{t(`method.${method}`)}</option>)}</select></Field>
        <p className="total"><span>{t("bills.amount")}</span><strong>{price ? rupees(paisa(price.total)) : "–"}</strong></p>
        <SendButton className="danger" disabled={!price}>{t("bills.pay-back")}</SendButton>
      </Form>
    </Sheet>
  );
}
