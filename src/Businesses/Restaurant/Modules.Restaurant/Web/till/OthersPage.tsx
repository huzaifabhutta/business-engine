import { type ReactNode, useState } from "react";
import { rupees } from "@pages/shared/amounts.js";
import { Icon } from "@screens/shared/Icon";
import { stateOf } from "../../Pages/cooking.js";
import { amountOf, data, minutesOf } from "../../Pages/data.js";
import { newDrafts } from "../../Pages/draft.js";
import { t } from "../connection";
import { useFloor } from "../floor/useFloor";
import type { Cooking } from "../floor/state";
import { type Draft, goTo, type OpenOrder } from "../orders/order";
import { PhoneSheet, TakeawaySheet } from "./new-orders";

/** The orders that have no table. */
export function OthersPage() {
  useFloor();
  const [open, setOpen] = useState<"takeaway" | "phone" | null>(null);
  const orders = (data.orders as OpenOrder[]).filter(order => !order.content.attributes?.table);
  const unsent = newDrafts() as Draft[];
  const close = () => setOpen(null);
  return (
    <>
      <div className="actions">
        <button type="button" className="main" onClick={() => setOpen("takeaway")}>{t("new-takeaway")}</button>
        <button type="button" className="main" onClick={() => setOpen("phone")}>{t("new-phone")}</button>
      </div>
      <div className="cards">
        {orders.length + unsent.length === 0 && <p className="empty">{t("no-orders")}</p>}
        {unsent.map(draft => <Card key={draft.orderId} orderId={draft.orderId}><strong>{draft.attributes.customer ?? t(draft.channel as "takeaway")}</strong><span className="badge">{t("not-sent")}</span></Card>)}
        {orders.map(order => <OrderCard key={order.content.orderId} order={order} />)}
      </div>
      {open === "takeaway" && <TakeawaySheet onClose={close} />}
      {open === "phone" && <PhoneSheet onClose={close} />}
    </>
  );
}

const Card = ({ orderId, children }: { orderId: string; children: ReactNode }) => <button type="button" className="card" onClick={() => goTo("order", orderId)}>{children}</button>;

function OrderCard({ order }: { order: OpenOrder }) {
  const { content, invoice } = order;
  const customer = content.attributes?.customer;
  const channel = t(content.channel as "takeaway");
  const cooking = stateOf([order]) as Cooking | null;
  return (
    <Card orderId={content.orderId}>
      <span className="table-head">
        <strong>{customer ?? channel}</strong>
        <span className="signs">{invoice && <span className="badge">{t("pay.awaiting")}</span>}{cooking && <span className={`sign ${cooking}`}><Icon name={cooking === "ready" ? "ready" : "kitchen"} />{t(cooking)}</span>}</span>
      </span>
      <span>{[customer && channel, content.fulfilment.method === "Delivery" && `${t("delivery")}: ${content.fulfilment.address}`].filter(part => part).join(" · ")}</span>
      <span className="card-foot">{rupees(amountOf(order))} · {t("minutes", { count: minutesOf(order) })}</span>
    </Card>
  );
}
