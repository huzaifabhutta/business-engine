import type { ReactNode } from "react";
import { rupees } from "@pages/shared/amounts.js";
import { Icon } from "@screens/shared/Icon";
import { t, type Table } from "../connection";
import { TableName, tableStyle } from "../room/Room";
import { type TableState, toneOf } from "./state";

interface TableProps {
  table: Table;
  state: TableState;
  open: () => void;

  /** Whether it is chosen, where somebody puts tables together. */
  isChosen?: boolean;
}

/** Wide enough for the waiter and the amount beside the number. */
const Wide = 150;

/** Where somebody puts tables together, the colour of paying means "chosen". */
const classOf = (state: TableState, isChosen?: boolean): string =>
  isChosen ? "chosen" : state.isTaken ? `taken ${isChosen === undefined ? toneOf(state) : state.cooking ?? ""}` : "free";
const whoOf = ({ orders, waiter }: TableState): string => orders > 1 ? t("order-count", { count: orders }) : waiter;

/** "Paid · Cooking", or only "Paid" while the guests eat. */
export const paidWords = ({ cooking }: TableState): string => cooking ? `${t("table.paid")} · ${t(cooking)}` : t("table.paid");

/** Everything about a table in words, for whoever cannot see the colours. */
function wordsOf(table: Table, state: TableState): string {
  const parts = [t("table", { name: table.name })];
  if (state.with) parts.push(t("with-table", { name: state.with }));
  if (state.isPaid) parts.push(whoOf(state), t("table.paid"));
  else if (state.isTaken) parts.push(whoOf(state), t("minutes", { count: state.minutes }), rupees(state.total));
  else parts.push(t("free"), t("seats", { count: table.seats }));
  if (state.due) parts.push(t("pay.awaiting"), rupees(state.due.amount), t("minutes", { count: state.due.minutes }));
  if (state.cooking) parts.push(t(state.cooking));
  if (state.isUnsaved) parts.push(t("not-sent"));
  return parts.join(", ");
}

export function TableInRoom({ table, state, open, isChosen }: TableProps) {
  const { className, style } = tableStyle(table);
  const isWide = Number((style as Record<string, unknown>)["--w"]) > Wide;
  return (
    <button type="button" className={`table ${classOf(state, isChosen)} ${className}`} style={style} data-table={table.name} aria-label={wordsOf(table, state)} aria-pressed={isChosen} onClick={open}>
      {isWide && state.isTaken && !state.with && <span className="table-top"><span>{whoOf(state)}</span>{!state.isPaid && <span>{rupees(state.total)}</span>}</span>}
      <TableName name={table.name} />
      {state.isUnsaved ? <span className="badge">{t("not-sent")}</span>
        : state.due && !state.with && toneOf(state) === "due" ? <><span className="table-more">{rupees(state.due.amount)}</span><span className="table-more">{t("minutes", { count: state.due.minutes })}</span></>
          : state.isTaken && <span className="table-more">{state.with ? t("with-table", { name: state.with }) : state.isPaid ? paidWords(state) : state.cooking ? <span className={`sign ${state.cooking}`}>{t(state.cooking)}</span> : t("minutes", { count: state.minutes })}</span>}
    </button>
  );
}

export function TableCard({ table, state, open, isChosen }: TableProps) {
  return (
    <button type="button" className={`table ${classOf(state, isChosen)}`} data-table={table.name} aria-pressed={isChosen} onClick={open}>
      <span className="table-head">
        <TableName name={table.name} />
        <span className="signs">{state.cooking && !state.with && <Sign cooking={state.cooking}>{t(state.cooking)}</Sign>}{state.due && !state.with && <Due minutes={state.due.minutes} />}{state.isUnsaved && <span className="badge">{t("not-sent")}</span>}</span>
      </span>
      {state.isTaken && !state.with && <span className="table-total">{state.isPaid ? t("table.paid") : rupees(state.total)}</span>}
      <span className="table-more">{state.with ? t("with-table", { name: state.with }) : state.isTaken ? <>{whoOf(state)} · {t("minutes", { count: state.minutes })}</> : <>{t("free")} · {t("seats", { count: table.seats })}</>}</span>
    </button>
  );
}

const Due = ({ minutes }: { minutes: number }) => <span className="badge">{t("pay.to-pay")} · {t("minutes", { count: minutes })}</span>;

// The word is always there too, because not everybody sees the difference between the colours.
const Sign = ({ cooking, children }: { cooking: string; children: ReactNode }) => (
  <span className={`sign ${cooking}`}><Icon name={cooking === "ready" ? "ready" : "kitchen"} />{children}</span>
);
