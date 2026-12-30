import type { ReactNode } from "react";
import { rupees } from "@pages/shared/amounts.js";
import { Icon } from "@screens/shared/Icon";
import { t, type Table } from "../connection";
import { TableName, tableStyle } from "../room/Room";
import type { TableState } from "./state";

interface TableProps {
  table: Table;
  state: TableState;
  open: () => void;
}

/** Wide enough for the waiter and the amount beside the number. */
const Wide = 150;

const classOf = ({ isTaken, cooking }: TableState): string => isTaken ? `taken ${cooking ?? ""}` : "free";
const whoOf = ({ orders, waiter }: TableState): string => orders > 1 ? t("order-count", { count: orders }) : waiter;

/** Everything about a table in words, for whoever cannot see the colours. */
function wordsOf(table: Table, state: TableState): string {
  const parts = [t("table", { name: table.name })];
  if (state.isTaken) parts.push(whoOf(state), t("minutes", { count: state.minutes }), rupees(state.total));
  else parts.push(t("free"), t("seats", { count: table.seats }));
  if (state.cooking) parts.push(t(state.cooking));
  if (state.isUnsaved) parts.push(t("not-sent"));
  return parts.join(", ");
}

export function TableInRoom({ table, state, open }: TableProps) {
  const { className, style } = tableStyle(table);
  const isWide = Number((style as Record<string, unknown>)["--w"]) > Wide;
  return (
    <button type="button" className={`table ${classOf(state)} ${className}`} style={style} data-table={table.name} aria-label={wordsOf(table, state)} onClick={open}>
      {isWide && state.isTaken && <span className="table-top"><span>{whoOf(state)}</span><span>{rupees(state.total)}</span></span>}
      <TableName name={table.name} />
      {state.isUnsaved ? <span className="badge">{t("not-sent")}</span>
        : state.isTaken && <span className="table-more">{state.cooking ? <span className={`sign ${state.cooking}`}>{t(state.cooking)}</span> : t("minutes", { count: state.minutes })}</span>}
    </button>
  );
}

export function TableCard({ table, state, open }: TableProps) {
  return (
    <button type="button" className={`table ${classOf(state)}`} data-table={table.name} onClick={open}>
      <span className="table-head">
        <TableName name={table.name} />
        <span className="signs">{state.cooking && <Sign cooking={state.cooking}>{t(state.cooking)}</Sign>}{state.isUnsaved && <span className="badge">{t("not-sent")}</span>}</span>
      </span>
      {state.isTaken && <span className="table-total">{rupees(state.total)}</span>}
      <span className="table-more">{state.isTaken ? <>{whoOf(state)} · {t("minutes", { count: state.minutes })}</> : <>{t("free")} · {t("seats", { count: table.seats })}</>}</span>
    </button>
  );
}

// The word is always there too, because not everybody sees the difference between the colours.
const Sign = ({ cooking, children }: { cooking: string; children: ReactNode }) => (
  <span className={`sign ${cooking}`}><Icon name={cooking === "ready" ? "ready" : "kitchen"} />{children}</span>
);
