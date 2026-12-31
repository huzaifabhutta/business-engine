import { useEffect, useState } from "react";
import { count, lineTotal, rupees } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { ActionButton } from "@screens/shared/Form";
import { hasTables, start, totalOf } from "../../Pages/data.js";
import { hasChanges } from "../../Pages/draft.js";
import { t } from "../connection";
import { isSent, saveOrder } from "../orders/approve";
import { Head } from "./Head";
import { attributesIn, cookingOfLine, type Draft, goHome, goTo, type Line, linesIn, titleIn, useOrder } from "../orders/order";
import { ReadyBar } from "./serve";
import { LineSheet } from "../orders/LineSheet";
import { openCancel } from "../orders/openCancel";

/** What guests ordered, how far it is, and what can be done with it. */
export function OrderPage({ orderId }: { orderId: string }) {
  const { draft, order, draw } = useOrder(orderId);
  const [open, setOpen] = useState<Line | null>(null);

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
        <div className="actions hand-end"><button type="button" onClick={() => openCancel(draft)}>{t("cancel-order")}</button></div>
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
    </div>
  );
}

function LineState({ draft, line }: { draft: Draft; line: Line }) {
  if (line.isNew || draft.edited[line.lineId]) return <span className="hand-state"><strong>{t(line.isNew ? "new-line" : "not-sent")}</strong></span>;
  const state = cookingOfLine(draft, line);
  return <span className={`hand-state ${state ?? ""}`}>{state ? <strong>{t(state === "served" ? "waiter.served" : state)}</strong> : rupees(lineTotal(line))}</span>;
}

/** Back from the menu: to the order, or to the tables if nothing was sent yet. */
export const leaveMenu = (draft: Draft): void => draft.isNew ? goTo(start()) : goTo("order", draft.orderId);
