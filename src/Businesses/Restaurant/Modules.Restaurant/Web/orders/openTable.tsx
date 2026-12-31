import { rupees } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { openOver } from "@screens/frame/openOver";
import { Sheet } from "@screens/shared/Sheet";
import { amountOf, minutesOf, ordersOfTable } from "../../Pages/data.js";
import { createDraft, draftsOfTable } from "../../Pages/draft.js";
import { type Table, t } from "../connection";
import { type Draft, goTo, type OpenOrder } from "./order";

/** The orders of a table, or a new one. With several, somebody has to choose. */
export function openTable(table: Table): void {
  const orders = ordersOfTable(table.tableId) as OpenOrder[];
  const unsent = draftsOfTable(table.tableId) as Draft[];
  const [only, ...others] = [...orders.map(order => order.content.orderId), ...unsent.map(draft => draft.orderId)];
  if (!only) goTo("order", createDraft("dine-in", { table: table.tableId }).orderId);
  else if (others.length === 0) goTo("order", only);
  else openOver(close => <OrdersSheet table={table} orders={orders} unsent={unsent} onClose={close} />);
}

function OrdersSheet({ table, orders, unsent, onClose }: { table: Table; orders: OpenOrder[]; unsent: Draft[]; onClose: () => void }) {
  const choose = (orderId: string) => () => { onClose(); goTo("order", orderId); };
  return (
    <Sheet title={t("table", { name: table.name })} onClose={onClose}>
      <div className="choices">
        {orders.map(order => (
          <button key={order.content.orderId} type="button" onClick={choose(order.content.orderId)}>
            <strong>{rupees(amountOf(order))}</strong>
            <span>{order.invoice ? t("pay.awaiting") : waiterOf(order)} · {t("minutes", { count: minutesOf(order) })}</span>
          </button>
        ))}
        {unsent.map(draft => <button key={draft.orderId} type="button" onClick={choose(draft.orderId)}><strong>{t("not-sent")}</strong></button>)}
      </div>
    </Sheet>
  );
}

// Nobody of the staff wrote down what guests ordered themselves.
const waiterOf = (order: OpenOrder): string => nameOf(order.content.attributes?.waiter) ?? t("by-guest");
