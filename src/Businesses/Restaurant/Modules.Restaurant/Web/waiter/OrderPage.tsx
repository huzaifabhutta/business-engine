import { useEffect, useState } from "react";
import { count, lineTotal, rupees, toThousandths } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { send } from "@screens/shared/engine";
import { ActionButton, Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { hasTables, start, totalOf } from "../../Pages/data.js";
import { changeLine, hasChanges, removeLine } from "../../Pages/draft.js";
import { t } from "../connection";
import { cancelOrder, isSent, saveOrder } from "./approve";
import { Head } from "./Head";
import { attributesIn, cookingOfLine, type Draft, goHome, goTo, type Line, linesIn, titleIn, useOrder } from "./order";
import { ReadyBar } from "./serve";
import { Steps } from "./Steps";

/** What guests ordered, how far it is, and what can be done with it. */
export function OrderPage({ orderId }: { orderId: string }) {
  const { draft, order, draw } = useOrder(orderId);
  const [open, setOpen] = useState<Line | null>(null);
  const [isCancelling, setCancelling] = useState(false);

  // New guests begin with the menu, and those who have the invoice only pay.
  const next = draft?.isNew ? "choose" : order?.invoice ? "pay" : null;
  useEffect(() => { if (next) location.replace(`#/${next}/${orderId}`); }, [next, orderId]);
  if (!draft || !order || next) return null;

  const lines = linesIn(draft);
  const waiter = nameOf(attributesIn(draft).waiter) as string | null;
  const isChanged = hasChanges(draft);
  return (
    <div className="hand">
      <Head title={titleIn(draft)} back={goHome}>{waiter && <small>{waiter}</small>}</Head>
      <div className="hand-body">
        <ReadyBar order={order.content} title={titleIn(draft)} />
        <h2>{t("waiter.ordered")}</h2>
        <ul className="hand-lines">
          {lines.map(line => (
            <li key={line.lineId} className={line.isNew || draft.edited[line.lineId] ? "new" : undefined}>
              <button type="button" onClick={() => setOpen(line)}>
                <b>{count(line.quantity)}</b>
                <span>{line.name}{line.attributes?.note && <small>{line.attributes.note}</small>}</span>
                <LineState draft={draft} line={line} />
              </button>
            </li>
          ))}
        </ul>
        {lines.length === 0 && <p className="hand-note">{t("order-empty")}</p>}
        <div className="actions hand-end"><button type="button" onClick={() => setCancelling(true)}>{t("cancel-order")}</button></div>
      </div>
      <div className="hand-foot">
        <p className="total"><span>{t("total")}</span><strong>{rupees(totalOf(lines))}</strong></p>
        {isChanged ? (
          <div className="hand-actions">
            <button type="button" onClick={() => goTo("choose", orderId)}>{t("show-menu")}</button>
            <ActionButton className="main" disabled={lines.length === 0} run={() => saveOrder(draft, draw)}>{t(isSent() ? "send-order" : "save-order")}</ActionButton>
          </div>
        ) : (
          <div className="hand-actions">
            {hasTables() && <button type="button" onClick={() => goTo("join", orderId)}>{t("tables")}</button>}
            <button type="button" className="main" onClick={() => goTo("pay", orderId)}>{t("waiter.bill")}</button>
            <button type="button" className="dark" onClick={() => goTo("choose", orderId)}>{t("show-menu")}</button>
          </div>
        )}
      </div>
      {open && <LineSheet draft={draft} line={open} onClose={() => { setOpen(null); draw(); }} />}
      {isCancelling && (
        <Sheet title={t("cancel-order")} onClose={() => setCancelling(false)}>
          <Form onSend={async values => { await cancelOrder(draft, values.text("reason"), send); setCancelling(false); }}>
            <Field label={t("cancel-why")}><input name="reason" required maxLength={200} autoComplete="off" autoFocus /></Field>
            <SendButton className="danger">{t("cancel-order")}</SendButton>
          </Form>
        </Sheet>
      )}
    </div>
  );
}

function LineState({ draft, line }: { draft: Draft; line: Line }) {
  if (line.isNew || draft.edited[line.lineId]) return <span className="hand-state"><strong>{t(line.isNew ? "new-line" : "not-sent")}</strong></span>;
  const state = cookingOfLine(draft, line);
  return <span className={`hand-state ${state ?? ""}`}>{state ? <strong>{t(state === "served" ? "waiter.served" : state)}</strong> : rupees(lineTotal(line))}</span>;
}

/** Another quantity or note, or nothing of it any more. It is only sent with the order. */
function LineSheet({ draft, line, onClose }: { draft: Draft; line: Line; onClose: () => void }) {
  const [quantity, setQuantity] = useState(toThousandths(line.quantity) ?? 1000);
  return (
    <Sheet title={line.name} onClose={onClose}>
      <Form onSend={async values => {
        const { note: before = "", ...others } = line.attributes ?? {};
        const note = values.text("note");
        const attributes = note ? { ...others, note } : others;
        const change: Partial<Line> = {};
        if (quantity !== toThousandths(line.quantity)) change.quantity = count(quantity / 1000);
        if (note !== before) change.attributes = Object.keys(attributes).length > 0 ? attributes : null;
        if (Object.keys(change).length > 0) changeLine(draft, line.lineId, change);
        onClose();
      }}>
        <Field label={t("note")}><input name="note" maxLength={200} defaultValue={line.attributes?.note ?? ""} autoComplete="off" /></Field>
        <Steps count={count(quantity / 1000)} less={quantity > 1000 ? () => setQuantity(quantity - 1000) : null} more={() => setQuantity(quantity + 1000)} name={line.name} />
        <div className="pair">
          <button type="button" className="danger" onClick={() => { removeLine(draft, line.lineId); onClose(); }}>{t("remove")}</button>
          <SendButton>{t("change")}</SendButton>
        </div>
      </Form>
    </Sheet>
  );
}

/** Back from the menu: to the order, or to the tables if nothing was sent yet. */
export const leaveMenu = (draft: Draft): void => draft.isNew ? goTo(start()) : goTo("order", draft.orderId);
