import { useState } from "react";
import * as api from "@pages/shared/api.js";
import { useMedia } from "@screens/shared/useMedia";
import { data } from "../../Pages/data.js";
import { openTable } from "../../Pages/floor.js";
import { openSoldOut, soldOutWords } from "../../Pages/sold-out.js";
import { type Area, type Table, t } from "../connection";
import { Room } from "../room/Room";
import { TableCard, TableInRoom } from "./tables";
import { areas, type Cooking, describe, linksIn, partsOf, shownTables, type TableState } from "./state";
import { useFloor } from "./useFloor";

type Shown = { table: Table; state: TableState };

/** Who wants to see only their own tables. The next person on this tablet sees all of them again. */
let onlyFor: string | null = null;

/** The room that was open last on this device. */
let lastArea: string | null = null;

/** The tables where they stand. A phone is too small for that, so it lists them. */
export function FloorPage() {
  const draw = useFloor();
  const isLarge = useMedia("(min-width: 700px)");
  const [areaId, setAreaId] = useState(lastArea);
  const me = api.person();
  const all: Shown[] = shownTables().map(table => ({ table, state: describe(table) }));
  const isOnlyMine = onlyFor === me?.userId;
  const taken = all.filter(o => o.state.isTaken).length;
  const due = all.filter(o => o.state.due && !o.state.with).length;
  const used = areas().filter(area => all.some(o => o.table.areaId === area.areaId));
  const area = used.find(a => a.areaId === areaId) ?? used[0];
  const inArea = (a: Area) => all.filter(o => o.table.areaId === a.areaId);
  const mine = all.filter(o => o.state.isMine);
  const show = (userId: string | null) => {
    onlyFor = userId;
    draw();
  };

  if (all.length === 0) return <p className="empty">{t("no-tables")} {api.may("restaurant.manage-tables") && t("no-tables-owner")}</p>;
  return (
    <>
      <div className="floor-head">
        <div className="groups">
          {!isLarge && <button type="button" aria-pressed={!isOnlyMine} onClick={() => show(null)}>{t("all-tables")}</button>}
          {isLarge && used.map(a => (
            <button key={a.areaId} type="button" aria-pressed={!isOnlyMine && a === area} onClick={() => { lastArea = a.areaId; setAreaId(a.areaId); show(null); }}>
              {a.name} <AreaSign tables={inArea(a)} />
            </button>
          ))}
          <button type="button" aria-pressed={isOnlyMine} onClick={() => show(me?.userId ?? null)}>{t("my-tables")}</button>
        </div>
        <p><span className="dot free" />{t("tables-free", { count: all.length - taken })}<span className="dot taken" />{t("tables-taken", { count: taken })}
          {due > 0 && <><span className="dot due" />{t("tables-due", { count: due })}</>}</p>
      </div>
      {isOnlyMine ? mine.length > 0 ? <Cards tables={mine} /> : <p className="empty">{t("no-tables-of-mine")}</p>
        : isLarge ? area && <Drawn area={area} tables={inArea(area)} />
          : used.map(a => <section key={a.areaId}><h1>{a.name}</h1><Cards tables={inOrder(inArea(a))} /></section>)}
      <div className="actions">
        {all.length > 1 && <button type="button" onClick={() => { location.hash = "#/join"; }}>{t("join-tables")}</button>}
        {data.dishes.length > 0 && <button type="button" onClick={openSoldOut}>{soldOutWords()}</button>}
      </div>
    </>
  );
}

function Drawn({ area, tables }: { area: Area; tables: Shown[] }) {
  const placed = tables.filter(o => o.table.isActive && o.table.place);
  const others = tables.filter(o => !placed.includes(o));
  return (
    <>
      <div className="floor-room">
        <Room tables={placed.map(o => o.table)} parts={partsOf(area)} links={linksIn(placed.map(o => o.table))}>
          {placed.map(o => <TableInRoom key={o.table.tableId} {...o} open={() => openTable(o.table)} />)}
        </Room>
      </div>
      {others.length > 0 && <Cards tables={others} />}
    </>
  );
}

const Cards = ({ tables }: { tables: Shown[] }) => (
  <div className="tables">{tables.map(o => <TableCard key={o.table.tableId} {...o} open={() => openTable(o.table)} />)}</div>
);

/** What needs somebody in a room that is not open. Guests who wait to pay come after their food. */
function AreaSign({ tables }: { tables: Shown[] }) {
  const worst = (["late", "ready"] satisfies Cooking[]).find(state => tables.some(o => o.state.cooking === state));
  if (worst) return <span className={`area-sign ${worst}`}>{t(worst)}</span>;
  return tables.some(o => o.state.due) ? <span className="area-sign due">{t("pay.to-pay")}</span> : null;
}

/** As one walks through the room: row by row, and in each from left to right. */
const inOrder = (tables: Shown[]): Shown[] => tables.toSorted((one, other) => rowOf(one) - rowOf(other) || (one.table.place?.x ?? 0) - (other.table.place?.x ?? 0));
const rowOf = ({ table }: Shown): number => table.place ? Math.floor(table.place.y / 100) : 100;
