import { rupees } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { person } from "@screens/shared/engine";
import { amountOf, data, minutesOf, tablesOf } from "../../Pages/data.js";
import { draftsOfTable } from "../../Pages/draft.js";
import { openTable } from "../orders/openTable";
import { openSoldOut, soldOutWords } from "../../Pages/sold-out.js";
import { type PaidTable, type Table, t } from "../connection";
import { areas, describe, shownTables } from "../floor/state";
import { paidWords } from "../floor/tables";
import { useFloor } from "../floor/useFloor";
import { cookingOf, type Draft, goTo, type OpenOrder, tableNames } from "../orders/order";
import { ReadyBar } from "./serve";

const waiterOf = (order: OpenOrder): string | undefined => order.content.attributes?.waiter;
const isAtTable = (order: OpenOrder): boolean => tablesOf(order.content.attributes).length > 0;
const placeOf = ({ content }: OpenOrder): string => isAtTable({ content } as OpenOrder) ? t("table", { name: tableNames(content.attributes) }) : content.attributes?.customer ?? t(content.channel as "takeaway");

/** What needs the waiter now, their own tables, the free ones, and those of the others. */
export function HomePage() {
  useFloor();
  const me = person()?.userId;
  const orders = data.orders as OpenOrder[];
  const isMine = (order: OpenOrder) => waiterOf(order) === me;

  // Nobody is the waiter of guests who ordered themselves, so all of them are told.
  const ready = orders.filter(order => isMine(order) || !waiterOf(order));
  const seated = orders.filter(isAtTable);
  const [mine, others] = [seated.filter(isMine), seated.filter(order => !isMine(order))];
  const tables = shownTables();
  const paid = (data.paid as PaidTable[]).filter(one => one.waiterId === me || !one.waiterId);
  const leadOf = (one: PaidTable) => tables.find(table => table.tableId === one.tableIds[0]);
  const namesOf = (one: PaidTable) => tableNames({ table: one.tableIds.join() });
  const unsent = [...new Set(tables.flatMap(table => draftsOfTable(table.tableId) as Draft[]))];
  const free = tables.filter(table => { const state = describe(table); return !state.isTaken && !state.isUnsaved; });
  const used = areas().filter(area => free.some(table => table.areaId === area.areaId));
  if (tables.length === 0) return <p className="empty">{t("no-tables")}</p>;
  return (
    <div className="hand">
      <div className="hand-body">
        {ready.map(order => <ReadyBar key={order.content.orderId} order={order.content} title={placeOf(order)} />)}
        {paid.map(one => <ReadyBar key={one.orderId} order={one} title={t("table", { name: namesOf(one) })} />)}
        <h2>{t("my-tables")}</h2>
        {mine.length + unsent.length + paid.length === 0 && <p className="hand-note">{t("no-tables-of-mine")}</p>}
        {unsent.map(draft => (
          <button key={draft.orderId} type="button" className="my-table due" data-table={tableNames(draft.attributes)} onClick={() => goTo("review", draft.orderId)}>
            <TableNumber name={tableNames(draft.attributes)} /><span><strong>{t("not-sent")}</strong></span>
          </button>
        ))}
        {mine.map(order => <MyTable key={order.content.orderId} order={order} />)}
        {paid.map(one => {
          const table = leadOf(one);
          return table && (
            <button key={one.orderId} type="button" className="my-table paid" data-table={namesOf(one)} onClick={() => openTable(table)}>
              <TableNumber name={namesOf(one)} /><span><strong>{paidWords(describe(table))}</strong></span>
            </button>
          );
        })}
        {used.map(area => (
          <section key={area.areaId}>
            <h2>{used.length > 1 ? `${t("free")} · ${area.name}` : t("free")}</h2>
            <div className="free-tables">
              {free.filter(table => table.areaId === area.areaId).map(table => <FreeTable key={table.tableId} table={table} />)}
            </div>
          </section>
        ))}
        {others.length > 0 && <h2>{t("waiter.others")}</h2>}
        {others.map(order => (
          <button key={order.content.orderId} type="button" className="my-table other" data-table={tableNames(order.content.attributes)} onClick={() => goTo("order", order.content.orderId)}>
            <TableNumber name={tableNames(order.content.attributes)} /><span>{nameOf(waiterOf(order)) ?? t("by-guest")}</span><State order={order} />
          </button>
        ))}
        {data.dishes.length > 0 && <div className="actions hand-end"><button type="button" onClick={openSoldOut}>{soldOutWords()}</button></div>}
      </div>
    </div>
  );
}

const TableNumber = ({ name }: { name: string }) => <span className={name.length > 3 ? "hand-number long-name" : "hand-number"}>{name}</span>;

function MyTable({ order }: { order: OpenOrder }) {
  const { content, invoice } = order;
  const cooking = cookingOf(content);
  const tone = cooking === "late" || cooking === "ready" ? cooking : invoice ? "due" : "";
  return (
    <button type="button" className={`my-table ${tone}`} data-table={tableNames(content.attributes)} onClick={() => goTo("order", content.orderId)}>
      <TableNumber name={tableNames(content.attributes)} />
      <span><strong>{rupees(amountOf(order))}</strong><small>{t("waiter.items", { count: content.lines.length })}</small></span>
      <State order={order} />
    </button>
  );
}

/** The colour is never alone. The word is always there too. */
function State({ order }: { order: OpenOrder }) {
  const cooking = cookingOf(order.content);
  return <span className="hand-state"><strong>{cooking === "late" || cooking === "ready" ? t(cooking) : order.invoice ? t("pay.to-pay") : cooking ? t(cooking) : ""}</strong><small>{t("minutes", { count: minutesOf(order) })}</small></span>;
}

const FreeTable = ({ table }: { table: Table }) => (
  <button type="button" data-table={table.name} onClick={() => openTable(table)}><TableNumber name={table.name} /><small>{t("seats", { count: table.seats })}</small></button>
);
