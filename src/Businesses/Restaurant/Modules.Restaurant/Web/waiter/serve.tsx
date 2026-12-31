import { count } from "@pages/shared/amounts.js";
import { ActionButton } from "@screens/shared/Form";
import { send, t } from "../connection";
import { readyOf } from "../orders/order";

/** Food that stands in the kitchen. It says so until somebody brought it to the guests. */
export function ReadyBar({ order, title }: { order: { orderId: string }; title: string }) {
  const tickets = readyOf(order);
  if (tickets.length === 0) return null;
  return (
    <section className="ready-bar">
      <p><strong>{t("waiter.ready", { place: title })}</strong>{tickets.flatMap(ticket => ticket.lines).map(line => `${count(line.quantity)} ${line.name}`).join(", ")}</p>
      <ActionButton run={() => send("restaurant.ServeTickets", { numbers: tickets.map(ticket => ticket.number), isServed: true })}>{t("waiter.mark-served")}</ActionButton>
    </section>
  );
}
