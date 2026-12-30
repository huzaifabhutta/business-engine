import { useState } from "react";
import { rupees } from "@pages/shared/amounts.js";
import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { useMedia } from "@screens/shared/useMedia";
import { data, tablesOf, titleOf, totalOf } from "../../Pages/data.js";
import { type Table, t } from "../connection";
import { useFloor } from "../floor/useFloor";
import { areas, describe, linksIn, partsOf, shownTables } from "../floor/state";
import { TableCard, TableInRoom } from "../floor/tables";
import { Room } from "../room/Room";
import { isUnsaved, mergedWith, type Order, orderOf, ownTables, putTogether, toggle } from "./choice";
import { linksOf } from "./links";

/** Chooses the tables of an order: further ones, another one instead, or ones whose order becomes one with it. Without an order, new guests get several tables. */
export function JoinPage({ orderId }: { orderId: string | null }) {
  useFloor();
  const isLarge = useMedia("(min-width: 700px)");
  const order = orderOf(orderId);
  const [chosen, setChosen] = useState<string[]>(() => ownTables(order));
  const [extra, setExtra] = useState<string[]>([]);
  const [isSending, setSending] = useState(false);
  const all: Table[] = shownTables();
  const used = areas().filter(area => all.some(table => table.areaId === area.areaId));
  const [areaId, setAreaId] = useState(() => all.find(table => table.tableId === chosen[0])?.areaId ?? used[0]?.areaId);
  const goBack = () => { location.hash = order ? `#/order/${orderId}` : "#/tables"; };

  const area = used.find(a => a.areaId === areaId) ?? used[0];
  if (!area || (orderId && !order && !isSending)) return <p className="empty">{t(orderId ? "order-gone" : "no-tables")} <button type="button" onClick={goBack}>{t("back")}</button></p>;
  const here = all.filter(table => table.areaId === area.areaId);
  const together = here.filter(table => chosen.includes(table.tableId));
  const chosenTables = all.filter(table => chosen.includes(table.tableId));
  const others = mergedWith(chosen, order, extra);
  const own = ownTables(order);
  const isPossible = (chosen.length > 0 || own.length === 0)
    && (order ? others.length > 0 || chosen.join() !== own.join() : chosen.length > 1);
  const withoutTable = (data.orders as Order[]).filter(o => o !== order && tablesOf(o.content.attributes).length === 0);

  const send = async () => {
    if (isUnsaved([order, ...others])) return say(t("save-first"), "bad");
    setSending(true);
    try {
      const id = await putTogether(chosen, order, others);
      if (order || others.length > 0) say(t("moved", { name: titleOf(orderOf(id)) }));
      location.hash = `#/order/${id}`;
    } finally { setSending(false); }
  };
  const propsOf = (table: Table) => ({
    table, state: describe(table), isChosen: chosen.includes(table.tableId), open: () => setChosen(toggle(chosen, table, order)),
  });
  return (
    <>
      <div className="floor-head">
        <div className="groups">
          {used.map(a => <button key={a.areaId} type="button" aria-pressed={a === area} onClick={() => setAreaId(a.areaId)}>{a.name}</button>)}
        </div>
      </div>
      <div className="plan-body">
        {isLarge ? (
          <Room tables={here.filter(o => o.isActive && o.place)} parts={partsOf(area)}
            links={[...linksIn(here, chosen), ...linksOf(together, here).map(link => ({ ...link, tone: "chosen" }))]}>
            {here.filter(o => o.isActive && o.place).map(table => <TableInRoom key={table.tableId} {...propsOf(table)} />)}
          </Room>
        ) : <div className="tables">{here.map(table => <TableCard key={table.tableId} {...propsOf(table)} />)}</div>}
        <section className="plan-panel join-panel">
          <h1>{t(orderId ? "order-tables" : "join-tables")}</h1>
          <p className="hint">{t(orderId ? "order-tables-hint" : "join-tables-hint")}</p>
          <p className="join-names" aria-live="polite">{chosenTables.map(table => table.name).join(" + ") || "–"}</p>
          <p>{t("seats", { count: chosenTables.reduce((sum, table) => sum + table.seats, 0) })}</p>
          {others.map(o => <p key={o.content.orderId} className="warning">{t("merge-warning", { name: titleOf(o), total: rupees(totalOf(o.content.lines)) })}</p>)}
          {order && withoutTable.length > 0 && (
            <fieldset>
              <legend>{t("join-with")}</legend>
              <div className="choices">
                {withoutTable.map(o => {
                  const id = o.content.orderId;
                  return (
                    <button key={id} type="button" aria-pressed={extra.includes(id)} onClick={() => setExtra(extra.includes(id) ? extra.filter(one => one !== id) : [...extra, id])}>
                      <strong>{titleOf(o)}</strong><span>{rupees(totalOf(o.content.lines))}</span>
                    </button>
                  );
                })}
              </div>
            </fieldset>
          )}
          <div className="pair">
            <button type="button" onClick={goBack}>{t("cancel")}</button>
            <ActionButton className="main" run={send} disabled={!isPossible}>
              {chosen.length === 0 ? t("join") : chosen.length === 1 ? t("use-table", { name: chosenTables[0]?.name ?? "" }) : t("use-tables", { count: chosen.length })}
            </ActionButton>
          </div>
        </section>
      </div>
    </>
  );
}
